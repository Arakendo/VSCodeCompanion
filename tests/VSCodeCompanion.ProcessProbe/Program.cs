using System.Diagnostics;

// A controlled process tree used only by cancellation/timeout tests.
if (args[0] == "child") { await Task.Delay(Timeout.InfiniteTimeSpan); return; }
if (args[0] == "flood")
{
    while (true) Console.Write(new string('x', 8192));
}
using var child = Process.Start(new ProcessStartInfo
{
    FileName = Environment.ProcessPath!, UseShellExecute = false, CreateNoWindow = true,
    ArgumentList = { "child" }
})!;
// Publish only after the writer closes, so the test never observes a locked/partial PID file.
File.WriteAllText(args[0] + ".tmp", $"{Environment.ProcessId},{child.Id}");
File.Move(args[0] + ".tmp", args[0]);
await Task.Delay(Timeout.InfiniteTimeSpan);

