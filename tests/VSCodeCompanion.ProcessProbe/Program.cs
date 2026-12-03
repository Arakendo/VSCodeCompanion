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
File.WriteAllText(args[0], $"{Environment.ProcessId},{child.Id}");
await Task.Delay(Timeout.InfiniteTimeSpan);

