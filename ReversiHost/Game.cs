using System.Text.Json;

namespace ReversiHost;

internal static class Rules
{
    public static int[][] Opening()
    {
        var board = Enumerable.Range(0, 8).Select(_ => new int[8]).ToArray();
        board[3][3] = board[4][4] = 2;
        board[3][4] = board[4][3] = 1;
        return board;
    }

    public static List<(int Row, int Col)> Flips(int[][] board, int side, int row, int col)
    {
        var result = new List<(int, int)>();
        if ((uint)row >= 8 || (uint)col >= 8 || board[row][col] != 0) return result;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dy == 0) continue;
            int y = row + dy, x = col + dx, start = result.Count;
            while ((uint)y < 8 && (uint)x < 8 && board[y][x] == 3 - side)
            {
                result.Add((y, x));
                y += dy;
                x += dx;
            }
            if ((uint)y >= 8 || (uint)x >= 8 || board[y][x] != side)
                result.RemoveRange(start, result.Count - start);
        }
        return result;
    }

    public static bool HasMove(int[][] board, int side)
    {
        for (int row = 0; row < 8; row++)
        for (int col = 0; col < 8; col++)
            if (Flips(board, side, row, col).Count > 0) return true;
        return false;
    }

    public static int[][] Apply(int[][] board, int side, int[]? move)
    {
        if (move is null)
        {
            if (HasMove(board, side)) throw new InvalidDataException("合法手がある局面でパスしました。");
            return board;
        }
        if (move.Length != 2) throw new InvalidDataException("着手座標には行と列が必要です。");
        var flips = Flips(board, side, move[0], move[1]);
        if (flips.Count == 0) throw new InvalidDataException("指定したマスには着手できません。");
        var next = board.Select(r => r.ToArray()).ToArray();
        next[move[0]][move[1]] = side;
        foreach (var (r, c) in flips) next[r][c] = side;
        return next;
    }
}

internal record Limits(double Startup, double Move, double Total);
internal record Turn(int Player, int[]? Move, double Elapsed, double Remaining);
internal record Outcome(string Kind, int? Winner, int? Player, string Stage, string Reason, int Black, int White);
internal sealed class Record
{
    public int Version { get; init; } = 1;
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset Started { get; init; } = DateTimeOffset.Now;
    public required string[] Players { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? HumanSide { get; init; }
    public required Limits Limits { get; init; }
    public int[][] Initial { get; init; } = Rules.Opening();
    public List<Turn> Turns { get; init; } = new();
    public Outcome? Result { get; set; }

    public List<int[][]> Positions()
    {
        if (Version != 1 || Players?.Length != 2 || Limits == null || Result == null ||
            Initial?.Length != 8 || Initial.Any(r => r?.Length != 8 || r.Any(v => v is < 0 or > 2)) ||
            Turns == null || Turns.Count > 120) throw new InvalidDataException("棋譜の形式を確認してください。");
        var positions = new List<int[][]> { Initial };
        foreach (var turn in Turns)
        {
            if (turn == null || turn.Player != (positions.Count % 2 == 1 ? 1 : 2))
                throw new InvalidDataException("棋譜の手番が一致しません。");
            positions.Add(Rules.Apply(positions[positions.Count - 1], turn.Player, turn.Move));
        }
        return positions;
    }

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "リバーシAI演習", "棋譜");
    public static Record Read(string path) => JsonSerializer.Deserialize<Record>(File.ReadAllText(path))
        ?? throw new InvalidDataException("空の棋譜です。");

    public string Save(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{Started:yyyyMMdd-HHmmss}_{Id:N}.json");
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
        return path;
    }
}
