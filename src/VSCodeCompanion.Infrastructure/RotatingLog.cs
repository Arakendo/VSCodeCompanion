using System.Text;

namespace VSCodeCompanion.Infrastructure;

/// <summary>Best-effort local diagnostics: two files, each bounded to 256 KiB.</summary>
public sealed class RotatingLog(string directory)
{
    private readonly object gate = new();
    public Task<string> ReadAsync() => Task.Run(() =>
    {
        lock (gate)
        {
            var path = Path.Combine(directory, "companion.log");
            var contents = new StringBuilder();
            foreach (var file in new[] { path + ".1", path })
                if (File.Exists(file)) contents.AppendLine(File.ReadAllText(file));
            return contents.Length == 0 ? "No diagnostic entries yet." : contents.ToString();
        }
    });
    public void Write(string category, string message)
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, "companion.log");
                var safeMessage = message.Replace('\r', ' ').Replace('\n', ' ');
                if (safeMessage.Length > 4096) safeMessage = safeMessage[..4096];
                var line = $"{DateTimeOffset.UtcNow:O} [{category}] {safeMessage}{Environment.NewLine}";
                if (File.Exists(path) && new FileInfo(path).Length + Encoding.UTF8.GetByteCount(line) > 262144)
                    File.Move(path, path + ".1", overwrite: true);
                File.AppendAllText(path, line, new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Diagnostics must never prevent launching, saving, or closing the app.
            }
        }
    }
}
