using Microsoft.Extensions.Logging;
using Photino.NET;

namespace Photino.Okf_Todo.Services;

public sealed class ApplicationLifetimeService(ILogger<ApplicationLifetimeService> logger)
{
    private Action<Action>? invokeOnUiThread;
    private Action? closeWindow;

    public void Attach(PhotinoWindow photinoWindow)
    {
        invokeOnUiThread = action => photinoWindow.Invoke(action);
        closeWindow = photinoWindow.Close;
    }

    internal void AttachForTesting(Action<Action> uiInvoker, Action closeAction)
    {
        invokeOnUiThread = uiInvoker;
        closeWindow = closeAction;
    }

    public ApplicationCloseResult RequestClose(TimeSpan? closeDelay = null)
    {
        var activeInvoker = invokeOnUiThread;
        var activeClose = closeWindow;
        if (activeInvoker is null || activeClose is null)
        {
            throw new InvalidOperationException("The application window is not ready.");
        }

        var delay = closeDelay ?? TimeSpan.FromMilliseconds(250);
        _ = Task.Run(async () =>
        {
            await Task.Delay(delay);
            logger.LogInformation("Closing OKF Todo after a prepared database operation.");
            activeInvoker(activeClose);
        });

        return new ApplicationCloseResult(true);
    }
}

public sealed record ApplicationCloseResult(bool Closing);
