using System.Diagnostics;
using OkfTodo.TestSupport;

namespace Okf_Todo.Tests;

public sealed class TestProcessTests
{
    [Fact]
    public async Task DrainsStderrBeforeTheChildCanReadInputAndWriteStdout()
    {
        var child = Shell(
            "[Console]::Error.Write(('x' * 262144)); [Console]::Out.Write([Console]::ReadLine())",
            "head -c 262144 /dev/zero >&2; read value; printf '%s' \"$value\"");
        var (exitCode, stdout, stderr) = await TestProcess.RunAsync(child, TimeSpan.FromSeconds(30), "ready");
        Assert.Equal(0, exitCode);
        Assert.Equal("ready", stdout);
        Assert.Equal(262144, stderr.Length);
    }

    [Fact]
    public async Task TimeoutStopsTheLaunchedProcessEvenWithBlockedInput()
    {
        var info = Shell("Start-Sleep -Seconds 30", "exec sleep 30");
        info.UseShellExecute = false;
        info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
        using var child = Process.Start(info)!;
        await Assert.ThrowsAsync<TimeoutException>(() =>
            TestProcess.CollectAsync(child, TimeSpan.FromSeconds(1), new string('x', 2_000_000)));
        Assert.True(child.HasExited);
    }

    [Fact]
    public async Task CallerCancellationStopsTheChildAndPreservesCancellation()
    {
        var info = Shell("Start-Sleep -Seconds 30", "exec sleep 30");
        info.UseShellExecute = false;
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        using var child = Process.Start(info)!;
        using var cancel = new CancellationTokenSource();
        var result = TestProcess.CollectAsync(child, TimeSpan.FromSeconds(30), cancellationToken: cancel.Token);
        await cancel.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
        Assert.Equal(cancel.Token, error.CancellationToken);
        Assert.True(child.HasExited);
    }

    [Fact]
    public async Task BlockedChildTimesOutEvenWhenNeitherPipeCloses()
    {
        var child = Shell("Start-Sleep -Seconds 30", "exec sleep 30");
        await Assert.ThrowsAsync<TimeoutException>(() => TestProcess.RunAsync(child, TimeSpan.FromMilliseconds(500)));
    }

    private static ProcessStartInfo Shell(string windows, string unix) =>
        OperatingSystem.IsWindows()
            ? new("powershell.exe") { CreateNoWindow = true, ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", windows } }
            : new("/bin/sh") { ArgumentList = { "-c", unix } };
}
