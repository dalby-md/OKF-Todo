using System.Diagnostics;

namespace OkfTodo.TestSupport;

internal static class TestProcess
{
    // Both pipes must be drained while the child is running. Bound the entire exchange,
    // including stdin and EOF, since a blocked read can prevent reaching WaitForExit.
    public static async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(
        ProcessStartInfo info, TimeSpan timeout, string? input = null)
    {
        info.UseShellExecute = false;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.RedirectStandardInput = input is not null;
        using var process = Process.Start(info)
            ?? throw new InvalidOperationException($"Could not start {info.FileName}.");
        using var deadline = new CancellationTokenSource(timeout);
        var token = deadline.Token;
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(token);
            var stderr = process.StandardError.ReadToEndAsync(token);
            if (input is not null)
            {
                await process.StandardInput.WriteLineAsync(input.AsMemory(), token).WaitAsync(token);
                process.StandardInput.Close();
            }

            await process.WaitForExitAsync(token);
            var output = await Task.WhenAll(stdout, stderr).WaitAsync(token);
            return (process.ExitCode, output[0], output[1]);
        }
        catch (OperationCanceledException ex) when (token.IsCancellationRequested)
        {
            throw new TimeoutException($"{info.FileName} exceeded {timeout}.", ex);
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                    // The child exited between the check and Kill.
                }
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }
}
