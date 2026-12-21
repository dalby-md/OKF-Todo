using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Photino.Okf_Todo.Services;

public sealed class ExternalLinkService(
    IExternalLinkLauncher launcher,
    ILogger<ExternalLinkService> logger)
{
    public ExternalLinkOpenResult Open(ExternalLinkOpenRequest request)
    {
        var url = request.Url?.Trim();
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !IsSupportedProjectUri(uri))
        {
            throw new BridgeException(
                "UnsupportedExternalLink",
                "The requested external link is not supported.");
        }

        try
        {
            launcher.Open(uri);
            logger.LogInformation("Opened external project link {ExternalUrl}.", url);
            return new ExternalLinkOpenResult(url);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not open external project link {ExternalUrl}.", url);
            throw new BridgeException(
                "ExternalLinkOpenFailed",
                "Could not open the project link in the default browser.");
        }
    }

    internal static bool IsSupportedProjectUri(Uri uri)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !uri.IsDefaultPort)
        {
            return false;
        }

        if (string.Equals(uri.Host, "dalby.md", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            var path = uri.AbsolutePath;
            return string.Equals(path, "/dalby-md/okf-todo", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/dalby-md/okf-todo/", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}

public interface IExternalLinkLauncher
{
    void Open(Uri uri);
}

public sealed class SystemExternalLinkLauncher : IExternalLinkLauncher
{
    private readonly Func<ProcessStartInfo, Process?> _startProcess;

    public SystemExternalLinkLauncher()
        : this(Process.Start)
    {
    }

    internal SystemExternalLinkLauncher(Func<ProcessStartInfo, Process?> startProcess)
    {
        _startProcess = startProcess;
    }

    public void Open(Uri uri)
    {
        // ShellExecute legitimately returns null when handing a URL off to an already-running browser.
        using var _ = _startProcess(new ProcessStartInfo
        {
            FileName = uri.AbsoluteUri,
            UseShellExecute = true
        });
    }
}

public sealed record ExternalLinkOpenRequest(string? Url);

public sealed record ExternalLinkOpenResult(string Url);
