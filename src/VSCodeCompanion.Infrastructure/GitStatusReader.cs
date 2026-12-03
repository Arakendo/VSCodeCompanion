using System.ComponentModel;
using System.Diagnostics;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed class GitStatusReader(string? executable = null, TimeSpan? timeout = null) : IGitStatusReader
{
    public async Task<GitStatus> ReadAsync(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            path = ProjectPaths.Normalize(path);
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.Directory) == 0)
                return Unavailable("The project path is not a directory.");
            var git = executable ?? FindGit();
            if (git is null) return Unavailable("Git was not found. Install Git and ensure git.exe is on PATH.");
            var result = await BoundedProcessRunner.RunAsync(BuildRequest(git, path), timeout ?? TimeSpan.FromSeconds(10), token);
            if (result.ExitCode == 0) return GitPorcelainParser.Parse(result.Output);
            if (result.Error.Contains("not a git repository", StringComparison.OrdinalIgnoreCase))
                return new(GitAvailability.NotRepository);
            if (result.Error.Contains("dubious ownership", StringComparison.OrdinalIgnoreCase))
                return Unavailable("Git refused this repository because of its ownership. Review its trust outside Companion; no safe.directory settings were changed.");
            return Unavailable($"Git exited with code {result.ExitCode}: {result.Error.Trim()[..Math.Min(result.Error.Trim().Length, 800)]}");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or TimeoutException or FormatException or ArgumentException)
        {
            return Unavailable(ex.Message);
        }
    }

    public static ProcessStartInfo BuildRequest(string executable, string path)
    {
        var request = new ProcessStartInfo { FileName = executable, WorkingDirectory = path };
        foreach (var argument in new[] { "--no-optional-locks", "--no-pager", "-c", "core.fsmonitor=false",
            "-c", "core.untrackedCache=false", "status", "--porcelain=v2", "--branch", "-z",
            "--untracked-files=normal", "--ignore-submodules=none", "--no-ahead-behind" })
            request.ArgumentList.Add(argument);
        // Inherited repository overrides must not redirect a check to another checkout.
        foreach (var key in request.Environment.Keys.Where(key =>
            key.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase) &&
            key is not "GIT_CONFIG_GLOBAL" and not "GIT_CONFIG_SYSTEM" and not "GIT_CONFIG_NOSYSTEM").ToArray())
            request.Environment.Remove(key);
        request.Environment["GIT_OPTIONAL_LOCKS"] = "0";
        request.Environment["GIT_NO_LAZY_FETCH"] = "1";
        request.Environment["GIT_TERMINAL_PROMPT"] = "0";
        request.Environment["GCM_INTERACTIVE"] = "Never";
        request.Environment["LC_ALL"] = "C";
        return request;
    }

    private static GitStatus Unavailable(string message) => new(GitAvailability.Unavailable, Error: message);
    internal static string? FindGit() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Trim().Trim('"')).Where(Path.IsPathFullyQualified)
            .Select(part => Path.Combine(part, OperatingSystem.IsWindows() ? "git.exe" : "git"))
            .FirstOrDefault(File.Exists);
}

