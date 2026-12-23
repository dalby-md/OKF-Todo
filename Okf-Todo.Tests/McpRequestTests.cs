using OkfTodo.TestSupport;

namespace Okf_Todo.Tests;

public sealed class McpRequestTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TimeoutNamesTheRequestAndCancelsTheTransport(bool observesCancellation)
    {
        var stalled = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken transport = default;
        var error = await Assert.ThrowsAsync<TimeoutException>(() => McpRequest.RunAsync("task_get", token =>
        {
            transport = token;
            return observesCancellation ? stalled.Task.WaitAsync(token) : stalled.Task;
        }, CancellationToken.None, TimeSpan.FromMilliseconds(100)).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Contains("task_get", error.Message);
        Assert.True(transport.IsCancellationRequested);
        Assert.Equal(42, await McpRequest.RunAsync("tools/list", _ => Task.FromResult(42), CancellationToken.None));
    }

    [Fact]
    public async Task CallerCancellationIsNotReportedAsATimeout()
    {
        using var caller = new CancellationTokenSource();
        var stalled = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = McpRequest.RunAsync("task_create", _ => stalled.Task, caller.Token);
        await caller.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Equal(caller.Token, error.CancellationToken);
    }
}
