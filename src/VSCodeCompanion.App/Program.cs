using Avalonia;
using VSCodeCompanion.Infrastructure;

namespace VSCodeCompanion.App;

internal static class Program
{
    internal static readonly RotatingLog Log = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VSCodeCompanion", "logs"));
    [STAThread]
    public static void Main(string[] args)
    {
        using var instance = new Mutex(true, "Local\\VSCodeCompanion.Desktop", out var firstInstance);
        if (!firstInstance) return;
        Log.Write("lifecycle", $"Starting VSCodeCompanion {typeof(Program).Assembly.GetName().Version}");
        try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception ex) { Log.Write("fatal", $"{ex.GetType().Name}: {ex.Message}"); throw; }
        finally { Log.Write("lifecycle", "Stopped"); instance.ReleaseMutex(); }
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}

