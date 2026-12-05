using Microsoft.Extensions.FileProviders;
using Photino.Okf_Todo;

namespace Okf_Todo.Tests;

public sealed class StaticFileServerResourceTests
{
    // PhotinoServer.CreateStaticFileServer builds a ManifestEmbeddedFileProvider for
    // "Resources/wwwroot" in the entry assembly. If that folder is not in the embedded
    // manifest, the app throws "Invalid path: 'Resources/wwwroot'" before its window opens.
    [Fact]
    public void EmbeddedManifest_ContainsTheFolderPhotinoServerOpens()
    {
        var exception = Record.Exception(() =>
            new ManifestEmbeddedFileProvider(typeof(Program).Assembly, "Resources/wwwroot"));

        Assert.Null(exception);
    }
}
