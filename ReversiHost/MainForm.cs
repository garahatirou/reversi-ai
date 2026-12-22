using System.Diagnostics;

namespace ReversiHost;

internal sealed class MainForm : Form
{
    private readonly BoardControl board = new();
    private readonly TextBox blackZip = new(), whiteZip = new(), python = new();
    private readonly NumericUpDown startup = Seconds(10), move = Seconds(3), total = Seconds(120);
    private readonly Button play = new(), open = new(), replay = new();
    private readonly Label status = new(), clocks = new(), history = new(), passNotice = new();
    private readonly FlowLayoutPanel navigation = new();
    private readonly Panel settings = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 80 };
    private readonly System.Windows.Forms.Timer replayTimer = new() { Interval = 1000 };
    private static readonly string PythonSetting = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReversiHost", "python.txt");
    private Record? record;
    private List<int[][]> positions = new();
    private View? live;
    private int? humanSide;
    private CancellationTokenSource? cancel;
    private bool closeAfterMatch;
    private int index;

    public MainForm()
    {
        Text = "リバーシAI演習";
        Icon = new Icon(typeof(MainForm), "ReversiHost.ico");
        Font = new Font("Yu Gothic UI", 10);
        BackColor = Color.FromArgb(246, 247, 242);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(850, 570);
        ClientSize = new Size(1020, 680);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        layout.Controls.Add(board, 0, 0);
        var sidebar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        layout.Controls.Add(sidebar, 1, 0);
        Controls.Add(layout);

        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 6, ColumnCount = 3 };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.Controls.Add(fields);
        settings.Height = 219;
        sidebar.Controls.Add(settings);
        AddPath(fields, 0, "黒 ZIP", blackZip, false);
        AddPath(fields, 1, "白 ZIP", whiteZip, false);
        AddPath(fields, 2, "Python", python, true);
#if NETFRAMEWORK
        Framework.Hint(blackZip, "空欄で人間が担当");
        Framework.Hint(whiteZip, "空欄で人間が担当");
        Framework.Hint(python, "空欄で標準の python");
#else
        blackZip.PlaceholderText = whiteZip.PlaceholderText = "空欄で人間が担当";
        python.PlaceholderText = "空欄で標準の python";
#endif
        foreach (var (row, label, control) in new[] { (3,"起動期限（秒）",startup), (4,"1手の上限（秒）",move), (5,"持ち時間（秒）",total) })
        {
            fields.Controls.Add(Caption(label), 0, row);
            fields.Controls.Add(control, 1, row);
        }
        try { if (File.Exists(PythonSetting)) python.Text = File.ReadAllText(PythonSetting); }
        catch (IOException) { }
        var actions = new FlowLayoutPanel { AutoSize = true };
        Configure(play, "対局開始", async () => { if (cancel != null) cancel.Cancel(); else await StartMatch(); });
        Configure(open, "棋譜を開く", LoadReplay);
        Configure(replay, "棋譜を再生", ToggleReplay);
        replay.Enabled = false;
        actions.Controls.AddRange([play, open, replay]);
        sidebar.Controls.Add(actions);
        passNotice.ForeColor = Color.DarkRed;
        passNotice.Visible = false;
        foreach (var label in new[] { status, passNotice, clocks, history })
        {
            label.AutoSize = true;
            label.Margin = new Padding(4, 12, 0, 0);
            sidebar.Controls.Add(label);
        }
        navigation.AutoSize = true;
        navigation.Enabled = false;
        foreach (var (label, target) in new (string, Func<int>)[] { ("最初", () => 0), ("前の手", () => index-1), ("次の手", () => index+1), ("最後", () => positions.Count-1) })
        {
            var button = new Button();
            Configure(button, label, () => { StopReplay(); ShowTurn(target()); });
            navigation.Controls.Add(button);
        }
        sidebar.Controls.Add(navigation);
        sidebar.Resize += (_, _) =>
        {
            settings.Width = Math.Max(260, sidebar.ClientSize.Width - 24);
            foreach (var label in new[] { status, passNotice, clocks, history }) label.MaximumSize = new Size(settings.Width, 0);
        };
        settings.Width = 345;
        status.Text = "片方のZIPを空欄にすると、その色をあなたが担当します。";
        board.MoveSelected += (row, col) =>
        {
            if (live?.HumanInput?.TrySetResult([row, col]) == true) board.SetInputSide(null);
        };
        timer.Tick += (_, _) => RefreshClocks();
        replayTimer.Tick += (_, _) =>
        {
            ShowTurn(index + 1);
            if (index == positions.Count - 1) StopReplay();
        };
        FormClosing += (_, e) =>
        {
            if (cancel == null) return;
            e.Cancel = true;
            closeAfterMatch = true;
            cancel.Cancel();
        };
        FormClosed += (_, _) => { timer.Dispose(); replayTimer.Dispose(); };
    }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
    private static NumericUpDown Seconds(decimal value) => new() { Minimum = 0.1m, Maximum = 86400, DecimalPlaces = 1, Value = value, Width = 92 };
    private static void Configure(Button b, string text, Action click)
    {
        b.AutoSize = true;
        b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        b.Padding = new Padding(5, 2, 5, 2);
        b.Text = text;
        b.Click += (_, _) => click();
    }
    private void AddPath(TableLayoutPanel layout, int row, string label, TextBox box, bool exe)
    {
        layout.Controls.Add(Caption(label), 0, row);
        box.Dock = DockStyle.Fill;
        layout.Controls.Add(box, 1, row);
        var button = new Button();
        Configure(button, "参照", () =>
        {
            using var dialog = new OpenFileDialog { Filter = exe ? "実行ファイル (*.exe)|*.exe" : "提出ZIP (*.zip)|*.zip" };
            if (dialog.ShowDialog(this) == DialogResult.OK) box.Text = dialog.FileName;
        });
        layout.Controls.Add(button, 2, row);
    }
    private static string ColorName(int side) => side == 1 ? "黒" : "白";
    private void SetBoard(int[][] position, int[]? last)
    {
        board.Position = position;
        board.LastMove = last;
        board.Invalidate();
    }
    private async Task StartMatch()
    {
        StopReplay();
        var zips = new[] { blackZip.Text.Trim(), whiteZip.Text.Trim() };
        string exe = python.Text.Trim().Trim('"');
        if (zips.All(z => z.Length == 0))
        {
            MessageBox.Show(this, "黒・白の少なくとも片方に対戦するZIPを指定してください。");
            return;
        }
        if (zips.Any(z => z.Length > 0 && !File.Exists(z)) || (exe.Length > 0 &&
            (!System.Text.RegularExpressions.Regex.IsMatch(exe, @"^([A-Za-z]:[\\/]|\\\\)") || !File.Exists(exe))))
        {
            MessageBox.Show(this, "黒・白のZIPと、指定したPython実行ファイルの場所を確認してください。");
            return;
        }
        cancel = new CancellationTokenSource();
        humanSide = zips[0].Length == 0 ? 1 : zips[1].Length == 0 ? 2 : null;
        passNotice.Visible = false;
        settings.Enabled = open.Enabled = replay.Enabled = navigation.Enabled = false;
        play.Text = "対局を中断";
        status.Text = "プレイヤーの準備中";
        history.Text = clocks.Text = "";
        SetBoard(Rules.Opening(), null);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PythonSetting)!);
            File.WriteAllText(PythonSetting, exe);
            var limits = new Limits((double)startup.Value, (double)move.Value, (double)total.Value);
            var progress = new Progress<View>(v =>
            {
                live = v;
                SetBoard(v.Board, v.Last);
                board.SetInputSide(v.HumanInput == null ? null : v.Side);
                status.Text = v.HumanInput == null ? $"第{v.Turn}手  {ColorName(v.Side)}の手番　／　{v.Message}"
                    : $"第{v.Turn}手  {ColorName(v.Side)}（あなた）の手番　輪のあるマスをクリックしてください。";
                if (v.PreviousHumanPass)
                {
                    passNotice.Text = $"第{v.Turn - 1}手　{ColorName(3 - v.Side)}（あなた）は打てるマスがないため、パスしました。";
                    passNotice.Visible = true;
                }
                RefreshClocks();
            });
            timer.Start();
            var token = cancel.Token;
            var game = await Task.Run(() => Match.Run(zips, exe, limits, ((IProgress<View>)progress).Report, token));
            Display(game, game.Turns.Count);
            history.Text = "保存先　" + game.Save(Record.Folder);
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, "対局または保存エラー"); }
        finally
        {
            timer.Stop();
            live = null;
            board.SetInputSide(null);
            cancel.Dispose();
            cancel = null;
            play.Text = "対局開始";
            settings.Enabled = open.Enabled = true;
            navigation.Enabled = record != null;
            replay.Enabled = positions.Count > 1;
            if (closeAfterMatch) Close();
        }
    }
    private void RefreshClocks()
    {
        if (live is not {} v) return;
        double elapsed = (Stopwatch.GetTimestamp() - v.Since) / (double)Stopwatch.Frequency;
        SetClocks(v.Board, Math.Max(0, v.Black - (v.Side == 1 ? elapsed : 0)), Math.Max(0, v.White - (v.Side == 2 ? elapsed : 0)), humanSide);
    }
    private void SetClocks(int[][] position, double black, double white, int? human)
    {
        string Clock(int side, double seconds) => side == human ? "あなた・時間制限なし" : $"残り {seconds:F1} 秒";
        clocks.Text = $"黒　{position.Sum(r => r.Count(v => v == 1))}石　{Clock(1, black)}\n白　{position.Sum(r => r.Count(v => v == 2))}石　{Clock(2, white)}";
    }
    private void Display(Record game, int target)
    {
        positions = game.Positions();
        record = game;
        navigation.Enabled = true;
        replay.Enabled = cancel == null && positions.Count > 1;
        ShowTurn(target);
    }
    private void ToggleReplay()
    {
        if (replayTimer.Enabled) { StopReplay(); return; }
        if (positions.Count < 2 || cancel != null) return;
        if (index == positions.Count - 1) ShowTurn(0);
        replay.Text = "一時停止";
        replayTimer.Start();
    }
    private void StopReplay()
    {
        replayTimer.Stop();
        replay.Text = "棋譜を再生";
    }
    private void ShowTurn(int target)
    {
        if (record?.Result is not {} result) return;
        if (cancel == null) passNotice.Visible = false;
        index = Math.Min(Math.Max(target, 0), record.Turns.Count);
        var turns = record.Turns.Take(index).ToArray();
        var last = turns.LastOrDefault();
        SetBoard(positions[index], last?.Move);
        double TimeFor(int side) => turns.LastOrDefault(t => t.Player == side)?.Remaining ?? record.Limits.Total;
        SetClocks(positions[index], TimeFor(1), TimeFor(2), record.HumanSide);
        string action = last == null ? "初期配置" : ColorName(last.Player) + " " + (last.Move is { Length: 2 } point ? $"{(char)('a'+point[1])}{point[0]+1}" : "パス") + $"　{last.Elapsed:F3} 秒";
        status.Text = $"黒 {record.Players[0]}　／　白 {record.Players[1]}\n{index} / {record.Turns.Count} 手　{action}";
        if (index == record.Turns.Count)
        {
            string winner = result.Winner is int w ? ColorName(w) + "の勝ち" : result.Kind == "正常終了" ? "引き分け" : "勝敗なし";
            string player = result.Player is int side ? "・" + ColorName(side) : "";
            status.Text += $"\n{result.Kind}　{winner}\n{result.Stage}{player}　{result.Reason}";
        }
    }
    private void LoadReplay()
    {
        StopReplay();
        using var dialog = new OpenFileDialog { Filter = "棋譜 (*.json)|*.json", InitialDirectory = Record.Folder };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Display(Record.Read(dialog.FileName), 0);
            passNotice.Visible = false;
            history.Text = dialog.FileName;
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, "棋譜を読み込めません"); }
    }
}
