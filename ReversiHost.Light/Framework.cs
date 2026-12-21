using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
    internal sealed class RequiredMemberAttribute : Attribute { }
    internal sealed class CompilerFeatureRequiredAttribute(string name) : Attribute
    {
        public string FeatureName { get; } = name;
    }
}
namespace System.Diagnostics.CodeAnalysis
{
    internal sealed class SetsRequiredMembersAttribute : Attribute { }
}

namespace ReversiHost
{
    internal static class Framework
    {
        public static void LoadLibraries()
        {
            var host = typeof(Framework).Assembly;
            var libraries = host.GetManifestResourceNames()
                .Where(n => n.StartsWith("lib.") && n.EndsWith(".dll"))
                .ToDictionary(n => n, n => new Lazy<Assembly>(() =>
                {
                    using var stream = host.GetManifestResourceStream(n)!;
                    using var buffer = new MemoryStream();
                    stream.CopyTo(buffer);
                    return Assembly.Load(buffer.ToArray());
                }), StringComparer.OrdinalIgnoreCase);
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
                libraries.TryGetValue("lib." + new AssemblyName(e.Name).Name + ".dll", out var dll)
                    ? dll.Value : null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr parameter, string text);

        public static void Hint(TextBox box, string text) =>
            box.HandleCreated += (_, _) => SendMessage(box.Handle, 0x1501, IntPtr.Zero, text);

        public static async Task<T> WaitAsync<T>(this Task<T> task, TimeSpan timeout, CancellationToken token)
        {
            if (task.IsCompleted) return await task;
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            var delay = Task.Delay(timeout, stop.Token);
            if (await Task.WhenAny(task, delay) == delay)
            {
                token.ThrowIfCancellationRequested();
                throw new TimeoutException();
            }
            stop.Cancel();
            return await task;
        }

        public static Task WaitForExitAsync(this Process process)
        {
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            process.Exited += (_, _) => done.TrySetResult(true);
            process.EnableRaisingEvents = true;
            if (process.HasExited) done.TrySetResult(true);
            return done.Task;
        }

        // Windows の引数規則に従い、引用符の直前と末尾のバックスラッシュをエスケープする。
        public static string Quote(string value) =>
            "\"" + Regex.Replace(value, @"(\\*)(""|\z)", m =>
                m.Groups[1].Value + m.Groups[1].Value + (m.Groups[2].Length == 0 ? "" : "\\\"")) + "\"";

        public static void KillTree(Process process)
        {
            try
            {
                using var kill = Process.Start(new ProcessStartInfo(
                    Path.Combine(Environment.SystemDirectory, "taskkill.exe"), $"/PID {process.Id} /T /F")
                    { UseShellExecute = false, CreateNoWindow = true });
                kill.WaitForExit(2000);
            }
            finally { if (!process.HasExited) process.Kill(); }
        }
    }
}
