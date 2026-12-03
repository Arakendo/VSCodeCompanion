using System.Diagnostics;
using System.Text;

namespace VSCodeCompanion.Infrastructure;

public sealed record ProcessResult(int ExitCode, string Output, string Error);

public static class BoundedProcessRunner
{
    public static async Task<ProcessResult> RunAsync(ProcessStartInfo request, TimeSpan timeout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        request.UseShellExecute = false;
        request.CreateNoWindow = true;
        request.RedirectStandardOutput = true;
        request.RedirectStandardError = true;
        request.RedirectStandardInput = true;
        request.StandardOutputEncoding = Encoding.UTF8;
        request.StandardErrorEncoding = Encoding.UTF8;
        using var process = new Process { StartInfo = request };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        process.Start();
        process.StandardInput.Close();
        var output = ReadBoundedAsync(process.StandardOutput, 4 * 1024 * 1024, deadline);
        var error = ReadBoundedAsync(process.StandardError, 64 * 1024, deadline);
        try
        {
            await Task.WhenAll(output, error, process.WaitForExitAsync(deadline.Token));
            return new(process.ExitCode, await output, await error);
        }
        catch
        {
            // Do not abandon an awaiting process: terminate the tree, reap the parent and drain readers.
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { } // It exited between inspection and Kill.
            await process.WaitForExitAsync(CancellationToken.None);
            try { await Task.WhenAll(output, error); } catch (Exception ex) when (ex is OperationCanceledException or IOException) { }
            if (token.IsCancellationRequested) throw new OperationCanceledException(token);
            if (output.IsFaulted) await output;
            if (error.IsFaulted) await error;
            if (deadline.IsCancellationRequested) throw new TimeoutException($"Git check exceeded {timeout.TotalSeconds:g} seconds.");
            throw;
        }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int limit, CancellationTokenSource cancellation)
    {
        var result = new StringBuilder();
        var buffer = new char[4096];
        try
        {
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellation.Token)) > 0)
            {
                if (result.Length + count > limit) throw new IOException("Git output exceeded the inspection limit.");
                result.Append(buffer, 0, count);
            }
            return result.ToString();
        }
        catch { await cancellation.CancelAsync(); throw; }
    }
}

