namespace OkfTodo.TestSupport;

internal static class McpRequest
{
    public static async Task<T> RunAsync<T>(string operation, Func<CancellationToken, Task<T>> send,
        CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var budget = timeout ?? TimeSpan.FromSeconds(45);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(budget);
        try
        {
            // Cancel the SDK request and also bound the wait if the transport stops responding.
            return await send(deadline.Token).WaitAsync(deadline.Token);
        }
        catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"MCP {operation} exceeded {budget}.", ex);
        }
    }
}
