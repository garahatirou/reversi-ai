using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace ReversiHost;

internal sealed class PlayerFault(int side, string kind, string message) : Exception(message)
{
    public int Side { get; } = side;
    public string Kind { get; } = kind;
}

internal sealed class Bot(int side) : IAsyncDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "ReversiHost", Guid.NewGuid().ToString("N"));
    private Process? process;
    private StreamWriter? input;
    private string diagnostic = "";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    public Task Exit { get; private set; } = Task.CompletedTask;

    public async Task Start(string zip, string python, double seconds, CancellationToken token)
    {
        try
        {
            ZipFile.ExtractToDirectory(zip, folder);
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "player.json")));
            var root = manifest.RootElement;
            var name = root.GetProperty("executable").GetString();
            if (name == null || string.IsNullOrWhiteSpace(name)) throw new InvalidDataException("executable が空です。");
            if (Path.IsPathRooted(name)) throw new InvalidDataException("提出物の executable は相対指定にしてください。");
            var local = Path.GetFullPath(Path.Combine(folder, name));
            if (!local.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("実行ファイルが展開先の外にあります。");
            bool usePython = name.Equals("python", StringComparison.OrdinalIgnoreCase) || name.Equals("python.exe", StringComparison.OrdinalIgnoreCase);
            var executable = usePython && python.Length > 0 ? python : File.Exists(local) ? local : name;
            if (executable == name && name != Path.GetFileName(name)) executable = local;
            var info = new ProcessStartInfo(executable)
            {
                WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Utf8
            };
            var args = root.GetProperty("args").EnumerateArray()
                .Select(arg => arg.GetString() ?? throw new InvalidDataException("引数には文字列を指定してください。"));
#if NETFRAMEWORK
            info.Arguments = string.Join(" ", args.Select(Framework.Quote));
#else
            info.StandardInputEncoding = Utf8;
            foreach (var arg in args) info.ArgumentList.Add(arg);
#endif
            token.ThrowIfCancellationRequested();
            var clock = Stopwatch.StartNew();
            process = Process.Start(info) ?? throw new IOException("起動できませんでした。");
#if NETFRAMEWORK
            input = new StreamWriter(process.StandardInput.BaseStream, Utf8);
#else
            input = process.StandardInput;
#endif
            Exit = process.WaitForExitAsync();
            _ = DrainErrors(process.StandardError);
            var ready = await Read().WaitAsync(TimeSpan.FromSeconds(Math.Max(0, seconds - clock.Elapsed.TotalSeconds)), token);
            if (clock.Elapsed.TotalSeconds >= seconds) throw new TimeoutException();
            if (ready.GetProperty("type").GetString() != "ready") throw new InvalidDataException("ready 通知を受信できませんでした。");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception e)
        {
            throw new PlayerFault(side, "提出エラー", e is TimeoutException ? "準備完了期限を超過しました。" : Detail(e.Message));
        }
    }

    private async Task DrainErrors(StreamReader reader)
    {
        var chunk = new char[512];
        try
        {
            int count;
            while ((count = await reader.ReadAsync(chunk, 0, chunk.Length)) > 0)
                Volatile.Write(ref diagnostic, new string(chunk, 0, count).Trim());
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException) { }
    }

    private string Detail(string message)
    {
        string log = Volatile.Read(ref diagnostic);
        return log.Length == 0 ? message : message + "  stderr: " + log;
    }

    private async Task<JsonElement> Read()
    {
        var line = await process!.StandardOutput.ReadLineAsync();
        if (line == null) throw new EndOfStreamException(Detail("応答前に標準出力が閉じました。"));
        using var doc = JsonDocument.Parse(line);
        return doc.RootElement.Clone();
    }

    public async Task<int[]?> Request(object message)
    {
        try
        {
            await input!.WriteLineAsync(JsonSerializer.Serialize(message));
            await input.FlushAsync();
            var reply = await Read();
            var move = reply.GetProperty("move");
            return move.ValueKind == JsonValueKind.Null ? null : move.EnumerateArray().Select(v => v.GetInt32()).ToArray();
        }
        catch (IOException e) { throw new PlayerFault(side, "途中終了", Detail(e.Message)); }
        catch (Exception e) { throw new PlayerFault(side, "反則", Detail("無効な着手応答です。 " + e.Message)); }
    }

    public async ValueTask DisposeAsync()
    {
        if (process != null)
        {
            try
            {
                try { input?.Close(); } catch (IOException) { }
                if (await Task.WhenAny(Exit, Task.Delay(500)) != Exit && !process.HasExited)
#if NETFRAMEWORK
                    Framework.KillTree(process);
                await Task.WhenAny(Exit, Task.Delay(2000));
#else
                    process.Kill(entireProcessTree: true);
                await Exit.WaitAsync(TimeSpan.FromSeconds(2));
#endif
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException or System.ComponentModel.Win32Exception) { }
            finally { process.Dispose(); }
        }
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
