using System.IO.Compression;
using ReversiHost;

if (args.Length != 2) throw new ArgumentException("引数: sample_player.zip python.exe");
var sample = Path.GetFullPath(args[0]);
var python = Path.GetFullPath(args[1]);
#if NETFRAMEWORK
Framework.LoadLibraries();
WindowsFormsSynchronizationContext.AutoInstall = false;
using (var form = new MainForm()) _ = form.Handle;
#endif
var temporary = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ReversiChecks-" + Guid.NewGuid().ToString("N")));
try
{
    void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK  " + name);
    }
    var settings = new Limits(10, 3, 120);
    var frames = new List<ReversiHost.View>();
    var game = await Match.Run([sample, sample], python, settings, frames.Add, CancellationToken.None);
    Check(game.Result is { Kind: "正常終了", Winner: 2, Black: 19, White: 45 }, "sample match 19:45 " + game.Result?.Reason);
    Check(game.Turns.Count == 64 && game.Turns.Count(t => t.Move == null) == 4, "60 moves and 4 passes");
    var restored = Record.Read(game.Save(temporary.FullName));
    var positions = restored.Positions();
    Check(positions.Count == frames.Count + 1 && frames.Select((f, i) =>
        f.Board.SelectMany(r => r).SequenceEqual(positions[i].SelectMany(r => r))).All(equal => equal), "all live positions match replay");
    Check(positions[positions.Count - 1].Sum(row => row.Count(v => v == 2)) == 45, "replay final board");
    foreach (int human in new[] { 1, 2 })
    {
        var zips = new[] { sample, sample };
        zips[human - 1] = "";
        var notices = new List<int>();
        var mixed = await Match.Run(zips, python, new Limits(10, 0.5, 120), frame =>
        {
            if (frame.PreviousHumanPass) notices.Add(frame.Turn - 1);
            if (frame.HumanInput is not {} input) return;
            if (frame.Side != human) throw new Exception("Wrong side requested human input");
            var chosen = game.Turns[frame.Turn - 1].Move ?? throw new Exception("Pass requested a click");
            if (frame.Turn <= 2)
                _ = Task.Delay(650).ContinueWith(_ => input.TrySetResult(chosen));
            else input.SetResult(chosen);
        }, CancellationToken.None);
        var saved = Record.Read(mixed.Save(temporary.FullName));
        Check(saved.Result is { Kind: "正常終了", Black: 19, White: 45 } && saved.HumanSide == human, $"human {human} full match and replay");
        Check(saved.Positions().Count == positions.Count && saved.Turns.Where(t => t.Player == human).All(t => t.Remaining == 120),
            "unlimited human clock");
        var passTurns = game.Turns.Select((t, i) => (t, i)).Where(p => p.t.Player == human && p.t.Move == null).Select(p => p.i + 1);
        Check(notices.SequenceEqual(passTurns), "automatic human pass notifications");
    }
    using (var stop = new CancellationTokenSource())
    {
        var stopped = await Match.Run(["", sample], python, settings, frame =>
        {
            if (frame.HumanInput != null) stop.Cancel();
        }, stop.Token);
        Check(stopped.Result?.Kind == "中断" && stopped.Turns.Count == 0, "cancel while waiting for human");
    }
    var pkg = Path.Combine(temporary.FullName, "player files");
    Directory.CreateDirectory(pkg);
    File.WriteAllText(Path.Combine(pkg,"player.json"), """{"executable":"python","args":["bot.py"]}""");
    async Task Fault(string code, string kind, double startup = 3, double move = 3)
    {
        File.WriteAllText(Path.Combine(pkg, "bot.py"), code);
        var zip = Path.Combine(temporary.FullName, Guid.NewGuid() + ".zip");
        ZipFile.CreateFromDirectory(pkg, zip);
        var bad = await Match.Run([zip,sample], python, new Limits(startup, move, 120), _ => {}, CancellationToken.None);
        Check(bad.Result?.Kind == kind && bad.Result.Player == 1 && bad.Result.Winner == (kind == "提出エラー" ? (int?)null : 2), kind + " " + bad.Result);
        Check(Record.Read(bad.Save(temporary.FullName)).Positions().Count == 1, "saved partial match");
    }
    const string ready = "print('{\"type\":\"ready\"}',flush=True)\ninput()\n";
    await Fault("print('bad ready',flush=True)", "提出エラー");
    await Fault("import time;time.sleep(5)", "提出エラー", startup: 0.5);
    await Fault(ready + "print('{\"move\":null}',flush=True)\ninput()", "反則");
    await Fault(ready + "print('invalid',flush=True)\ninput()", "反則");
    await Fault(ready + "raise SystemExit()", "途中終了");
    await Fault(ready + "import time; time.sleep(5)", "時間切れ", move: 0.15);
}
finally { temporary.Delete(recursive: true); }
