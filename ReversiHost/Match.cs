using System.Diagnostics;

namespace ReversiHost;

internal record View(int[][] Board, int Side, int Turn, int[]? Last, double Black, double White, long Since, string Message,
    TaskCompletionSource<int[]?>? HumanInput, bool PreviousHumanPass);

internal static class Match
{
    public static async Task<Record> Run(string[] zips, string python, Limits limits, Action<View> update, CancellationToken token)
    {
        if (zips.Length != 2 || zips.All(string.IsNullOrEmpty))
            throw new ArgumentException("少なくとも片方のZIPを指定してください。");
        int humanIndex = Array.IndexOf(zips, "");
        var game = new Record {
            Players = zips.Select(z => z.Length == 0 ? "あなた" : Path.GetFileNameWithoutExtension(z)!).ToArray(),
            HumanSide = humanIndex >= 0 ? humanIndex + 1 : null,
            Limits = limits
        };
        var board = game.Initial;
        var remaining = new[] { limits.Total, limits.Total };
        var bots = zips.Select((zip, i) => zip.Length == 0 ? null : new Bot(i + 1)).ToArray();
        bool started = false;
        string stage = "起動";
        int side = 1;
        void Finish(string kind, int? winner, int? player, string reason)
        {
            int black = board.Sum(row => row.Count(v => v == 1));
            int white = board.Sum(row => row.Count(v => v == 2));
            game.Result = new(kind, winner, player, stage, reason, black, white);
        }
        try
        {
            await Task.WhenAll(bots.Select((bot, i) => bot == null ? Task.CompletedTask :
                Task.Run(() => bot.Start(zips[i], python, limits.Startup, token), token)));
            for (int i = 0; i < 2; i++)
                if (bots[i]?.Exit.IsCompleted == true) throw new PlayerFault(i + 1, "提出エラー", "対局開始前に終了しました。");
            started = true;
            string lastAction = "対局開始";
            while (Rules.HasMove(board, side) || Rules.HasMove(board, 3 - side))
            {
                token.ThrowIfCancellationRequested();
                int turn = game.Turns.Count + 1;
                stage = $"第{turn}手";
                int me = side - 1, other = 1 - me;
                var request = new { type = "move", player = side, board, remaining_time = remaining[me],
                    opponent_remaining_time = remaining[other], move_time_limit = limits.Move };
                double budget = Math.Min(limits.Move, remaining[me]);
                long start = Stopwatch.GetTimestamp();
                var bot = bots[me];
                var input = bot == null && Rules.HasMove(board, side)
                    ? new TaskCompletionSource<int[]?>(TaskCreationOptions.RunContinuationsAsynchronously) : null;
                var previous = game.Turns.LastOrDefault();
                update(new(board, side, turn, previous?.Move, remaining[0], remaining[1], start, lastAction,
                    input, previous is { Move: null } && previous.Player == game.HumanSide));
                var reply = bot != null ? bot.Request(request) : input?.Task ?? Task.FromResult<int[]?>(null);
                var deadline = bot == null ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(budget);
                if (bots[other] is {} opponent &&
                    await Task.WhenAny(reply, opponent.Exit).WaitAsync(deadline, token) == opponent.Exit)
                    throw new PlayerFault(other + 1, "途中終了", "手番を待つ間に終了しました。");
                var move = await reply.WaitAsync(deadline, token);
                double elapsed = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
                if (bot != null)
                {
                    if (elapsed >= budget) throw new TimeoutException();
                    remaining[me] -= elapsed;
                }
                board = Rules.Apply(board, side, move);
                game.Turns.Add(new(side, move, elapsed, remaining[me]));
                lastAction = $"{(side == 1 ? "黒" : "白")} " + (move == null ? "パス" : $"{(char)('a' + move[1])}{move[0] + 1}");
                side = 3 - side;
            }
            stage = "終局";
            int margin = board.Sum(row => row.Count(v => v == 1) - row.Count(v => v == 2));
            Finish("正常終了", margin == 0 ? null : margin > 0 ? 1 : 2, null, "両者に合法手がありません。");
        }
        catch (OperationCanceledException) { Finish("中断", null, null, "利用者が対局を中断しました。"); }
        catch (PlayerFault e) { Finish(e.Kind, started ? 3 - e.Side : null, e.Side, e.Message); }
        catch (TimeoutException) { Finish("時間切れ", 3 - side, side, "応答期限を超過しました。"); }
        catch (InvalidDataException e) { Finish("反則", 3 - side, side, e.Message); }
        catch (Exception e) { Finish("無効", null, null, e.Message); }
        finally { await Task.WhenAll(bots.OfType<Bot>().Select(bot => bot.DisposeAsync().AsTask())); }
        return game;
    }
}
