using System.Diagnostics;

namespace OkfTodo.TestSupport;

internal static class TestProcess
{
    // Both pipes must be drained while the child is running. Bound the entire exchange,
    // including stdin and EOF, since a blocked read can prevent reaching WaitForExit.
    public static async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(
        ProcessStartInfo info, TimeSpan timeout, string? input = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        info.UseShellExecute = false;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.RedirectStandardInput = input is not null;
        using var process = Process.Start(info)
            ?? throw new InvalidOperationException($"Could not start {info.FileName}.");
        return await CollectAsync(process, timeout, input, cancellationToken);
    }

    // Desktop sessions validate and launch their own second instance before handing it over.
    public static async Task<(int ExitCode, string Stdout, string Stderr)> CollectAsync(
        Process process, TimeSpan timeout, string? input = null, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var token = deadline.Token;
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(token);
            var stderr = process.StandardError.ReadToEndAsync(token);
            if (input is not null)
            {
                await WriteAsync(process, input, token);
                process.StandardInput.Close();
            }

            await process.WaitForExitAsync(token);
            var output = await Task.WhenAll(stdout, stderr).WaitAsync(token);
            return (process.ExitCode, output[0], output[1]);
        }
        catch (OperationCanceledException ex) when (token.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"{process.StartInfo.FileName} exceeded {timeout}.", ex);
        }
        finally
        {
            await StopAsync(process);
        }
    }

    // Write directly to the pipe so disposal never has a pending text buffer to flush.
    public static Task WriteAsync(Process process, string input, CancellationToken token) =>
        process.StandardInput.BaseStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(input), token)
            .AsTask().WaitAsync(token);

    public static async Task StopAsync(Process process)
    {
        if (process.HasExited) return;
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
