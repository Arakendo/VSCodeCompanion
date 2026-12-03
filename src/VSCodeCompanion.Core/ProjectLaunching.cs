namespace VSCodeCompanion.Core;

public enum LaunchTarget { Editor, Terminal, Explorer }

public sealed record LaunchPreferences
{
    // Empty means discover VS Code. Custom editors receive the folder as their sole argument.
    public string EditorExecutable { get; init; } = "";
    public string Terminal { get; init; } = "Automatic";

    public void Validate()
    {
        if (EditorExecutable is null || Terminal is not ("Automatic" or "PowerShell" or "Windows Terminal"))
            throw new ArgumentException("Invalid launch preferences.");
        if (EditorExecutable.Length > 0 &&
            (!Path.IsPathFullyQualified(EditorExecutable) || !Path.GetExtension(EditorExecutable).Equals(".exe", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose an absolute path to an editor .exe file.");
    }
}

public interface IProjectLauncher
{
    Task<string> LaunchAsync(string projectPath, LaunchTarget target, LaunchPreferences preferences);
}

