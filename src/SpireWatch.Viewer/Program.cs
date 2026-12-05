namespace SpireWatch.Viewer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        int? gameProcessId = null;
        if (args is ["--game-pid", var pid] && int.TryParse(pid, out var value) &&
            value > 0 && Console.IsInputRedirected)
        {
            gameProcessId = value;
        }
        else if (args.Length != 0)
        {
            return;
        }

        var localData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        var profile = Path.Combine(string.IsNullOrWhiteSpace(localData)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localData, "SpireWatch");
        Directory.CreateDirectory(profile);
        using var viewer = new ViewerWindow(gameProcessId, profile);
        using var context = new ApplicationContext();
        viewer.FormClosed += (_, _) => context.ExitThread();
        viewer.Start();
        Application.Run(context);
    }
}
