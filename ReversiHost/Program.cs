namespace ReversiHost;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
#if NETFRAMEWORK
        Framework.LoadLibraries();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#else
        ApplicationConfiguration.Initialize();
#endif
        Application.Run(new MainForm());
    }
}
