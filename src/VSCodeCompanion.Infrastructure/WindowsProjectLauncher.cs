using System.ComponentModel;
using System.Diagnostics;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed record InstalledTools(string? Code, string? WindowsTerminal, string? PowerShell, string Explorer);

public interface IToolLocator { InstalledTools Locate(); }
public interface IProcessStarter { void Start(ProcessStartInfo request); }

public sealed class WindowsToolLocator : IToolLocator
{
    public InstalledTools Locate()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return new(
            FirstFile(Path.Combine(local, "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(programFiles, "Microsoft VS Code", "Code.exe"), FindOnPath("Code.exe"),
                FindCodeBesideShim()),
            FirstFile(Path.Combine(local, "Microsoft", "WindowsApps", "wt.exe"), FindOnPath("wt.exe")),
            FirstFile(FindOnPath("pwsh.exe"), Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe")),
            Path.Combine(windows, "explorer.exe"));
    }

    private static IEnumerable<string> PathDirectories() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim().Trim('"')).Where(Path.IsPathFullyQualified);
    private static string? FindOnPath(string name) => FirstFile(PathDirectories().Select(p => Path.Combine(p, name)).ToArray());
    private static string? FindCodeBesideShim() =>
        FirstFile(PathDirectories().Where(p => File.Exists(Path.Combine(p, "code.cmd")))
            .Select(p => Path.GetFullPath(Path.Combine(p, "..", "Code.exe"))).ToArray());
    private static string? FirstFile(params string?[] paths) => paths.FirstOrDefault(p => p is not null && File.Exists(p));
}

public sealed class ProcessStarter : IProcessStarter
{
    public void Start(ProcessStartInfo request)
    {
        using var process = Process.Start(request);
        if (process is null) throw new IOException("The operating system did not start the requested application.");
    }
}

public sealed class WindowsProjectLauncher(IToolLocator locator, IProcessStarter starter) : IProjectLauncher
{
    public Task<string> LaunchAsync(string projectPath, LaunchTarget target, LaunchPreferences preferences) => Task.Run(() =>
    {
        var path = ProjectPaths.Normalize(projectPath);
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.Directory) == 0)
                throw new DirectoryNotFoundException("The project path is no longer a folder. Use Locate folder.");
            // Opening enumeration forces an access check without scanning the project.
            using var entries = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            _ = entries.MoveNext();
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException)
        {
            throw new DirectoryNotFoundException("The project folder is missing. Use Locate folder to update its path.", ex);
        }

        var (request, tool) = BuildRequest(path, target, preferences, locator.Locate());
        if (!File.Exists(request.FileName))
            throw new FileNotFoundException($"{tool} was not found. Open launch settings and choose an installed tool.");
        try { starter.Start(request); }
        catch (Win32Exception ex)
        {
            throw new IOException($"Could not start {tool}: {ex.Message}. Check launch settings.", ex);
        }
        return tool;
    });

    // Pure construction makes argument boundaries testable without launching user applications.
    public static (ProcessStartInfo Request, string Tool) BuildRequest(
        string path, LaunchTarget target, LaunchPreferences preferences, InstalledTools tools)
    {
        preferences.Validate();
        path = ProjectPaths.Normalize(path);
        string executable;
        string tool;
        string[] arguments;
        switch (target)
        {
            case LaunchTarget.Editor:
                var custom = preferences.EditorExecutable.Length > 0;
                executable = custom ? preferences.EditorExecutable : Require(tools.Code, "VS Code");
                tool = custom ? Path.GetFileNameWithoutExtension(executable) : "VS Code";
                arguments = !custom || Path.GetFileName(executable).Equals("Code.exe", StringComparison.OrdinalIgnoreCase)
                    ? ["--new-window", path] : [path];
                break;
            case LaunchTarget.Explorer:
                executable = tools.Explorer;
                tool = "Explorer";
                arguments = [path];
                break;
            case LaunchTarget.Terminal:
                // wt treats semicolons as command separators even beyond shell parsing.
                // Use PowerShell directly for those paths, never escape a command string.
                var useTerminal = preferences.Terminal != "PowerShell" && !path.Contains(';');
                if (useTerminal && preferences.Terminal == "Windows Terminal")
                    _ = Require(tools.WindowsTerminal, "Windows Terminal");
                var shell = Require(tools.PowerShell, "PowerShell");
                if (useTerminal && tools.WindowsTerminal is { } terminal)
                {
                    executable = terminal;
                    tool = "Windows Terminal";
                    arguments = ["-w", "new", "new-tab", "-d", path, shell, "-NoLogo", "-NoProfile", "-NoExit"];
                }
                else
                {
                    executable = shell;
                    tool = "PowerShell";
                    arguments = ["-NoLogo", "-NoProfile", "-NoExit"];
                }
                break;
            default: throw new ArgumentOutOfRangeException(nameof(target));
        }
        var request = new ProcessStartInfo
        {
            FileName = executable, WorkingDirectory = path, UseShellExecute = false
        };
        foreach (var argument in arguments) request.ArgumentList.Add(argument);
        return (request, tool);
    }

    private static string Require(string? executable, string name) =>
        executable ?? throw new FileNotFoundException($"{name} was not found. Open launch settings and choose an installed tool.");
}

