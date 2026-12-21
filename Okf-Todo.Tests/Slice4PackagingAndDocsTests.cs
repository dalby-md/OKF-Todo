using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Photino.Okf_Todo.Mcp;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class Slice4PackagingAndDocsTests
{
    [Theory]
    [InlineData("https://dalby.md")]
    [InlineData("https://dalby.md/projects/okf-todo")]
    [InlineData("https://dalby.md/projects/okf-todo/releases")]
    [InlineData("https://github.com/dalby-md/OKF-Todo")]
    [InlineData("https://github.com/dalby-md/okf-todo")]
    [InlineData("https://github.com/dalby-md/OKF-Todo/issues")]
    [InlineData("https://github.com/dalby-md/OKF-Todo/blob/main/docs/DATA_MODEL.md")]
    public void ExternalLinkService_AllowsDalbyMdAndOkfTodoGitHubUrls(string allowedUrl)
    {
        var recordingLauncher = new RecordingExternalLinkLauncher();
        var service = new ExternalLinkService(recordingLauncher, NullLogger<ExternalLinkService>.Instance);

        var result = service.Open(new ExternalLinkOpenRequest(allowedUrl));

        Assert.Equal(allowedUrl, result.Url);
        Assert.Single(recordingLauncher.OpenedUris);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://dalby.md")]
    [InlineData("https://evil.example.com/dalby.md")]
    [InlineData("https://github.com/dalby-md/other-repo")]
    [InlineData("https://github.com/dalby-md/okf-todo-fork")]
    [InlineData("https://user:pass@dalby.md/projects/okf-todo")]
    [InlineData("https://dalby.md:8443/projects/okf-todo")]
    [InlineData("javascript:alert(1)")]
    public void ExternalLinkService_RejectsUnsupportedOriginsSchemesPortsAndCredentials(string rejectedUrl)
    {
        var recordingLauncher = new RecordingExternalLinkLauncher();
        var service = new ExternalLinkService(recordingLauncher, NullLogger<ExternalLinkService>.Instance);

        var exception = Assert.Throws<BridgeException>(() => service.Open(new ExternalLinkOpenRequest(rejectedUrl)));

        Assert.Equal("UnsupportedExternalLink", exception.Code);
        Assert.Empty(recordingLauncher.OpenedUris);
    }

    [Fact]
    public async Task PackagingSafetyAndScripts_RejectBareAppDataPathsDeriveCsprojVersionAndRemoveAlphaScripts()
    {
        var repoRoot = FindRepoRoot();

        Assert.False(File.Exists(Path.Combine(repoRoot, "build_all.ps1")));
        Assert.False(File.Exists(Path.Combine(repoRoot, "installer", "create_label.ps1")));
        Assert.False(File.Exists(Path.Combine(repoRoot, "installer", "update_release_exe.ps1")));

        var buildInstaller = await File.ReadAllTextAsync(Path.Combine(repoRoot, "installer", "build-installer.ps1"));
        Assert.Contains("Resolve-ProjectVersionPrefix", buildInstaller, StringComparison.Ordinal);
        Assert.Contains("https://timestamp.digicert.com", buildInstaller, StringComparison.Ordinal);
        Assert.DoesNotContain("http://timestamp.digicert.com", buildInstaller, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(@"wwwroot\help\using-okf-todo.md", buildInstaller, StringComparison.Ordinal);

        var buildMsixStore = await File.ReadAllTextAsync(Path.Combine(repoRoot, "packaging", "msix", "build-msix-store.ps1"));
        Assert.Contains("Resolve-StorePackageVersion", buildMsixStore, StringComparison.Ordinal);

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "Okf-Todo.PackagingTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var bareLocalAppDataIss = Path.Combine(tempDir, "bare-localappdata.iss");
            await File.WriteAllTextAsync(
                bareLocalAppDataIss,
                "[UninstallDelete]\nType: filesandordirs; Name: \"{localappdata}\\Okf-Todo\"\n");

            var bareUserAppDataIss = Path.Combine(tempDir, "bare-userappdata.iss");
            await File.WriteAllTextAsync(
                bareUserAppDataIss,
                "[Dirs]\nName: \"{userappdata}/Okf-Todo\"\n");

            var safeProgramsIss = Path.Combine(tempDir, "safe-programs.iss");
            await File.WriteAllTextAsync(
                safeProgramsIss,
                "[Setup]\nDefaultDirName={localappdata}\\Programs\\Okf-Todo\n");

            var safetyScript = Path.Combine(repoRoot, "packaging", "packaging-safety.ps1");
            var realIss = Path.Combine(repoRoot, "installer", "Okf-Todo.iss");

            var bareLocalExit = await RunPowerShellSafetyCheckAsync(safetyScript, bareLocalAppDataIss);
            Assert.NotEqual(0, bareLocalExit.ExitCode);
            Assert.Contains("Packaging safety violation", bareLocalExit.Output, StringComparison.Ordinal);

            var bareUserExit = await RunPowerShellSafetyCheckAsync(safetyScript, bareUserAppDataIss);
            Assert.NotEqual(0, bareUserExit.ExitCode);
            Assert.Contains("Packaging safety violation", bareUserExit.Output, StringComparison.Ordinal);

            var safeProgramsExit = await RunPowerShellSafetyCheckAsync(safetyScript, safeProgramsIss);
            Assert.Equal(0, safeProgramsExit.ExitCode);

            var realIssExit = await RunPowerShellSafetyCheckAsync(safetyScript, realIss);
            Assert.Equal(0, realIssExit.ExitCode);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task CanonicalHelpGlossaryMcpDescriptionsAndFossFiles_StaySynchronizedAndFreeOfTracking()
    {
        var repoRoot = FindRepoRoot();
        var canonicalHelpDir = Path.Combine(repoRoot, "docs", "help");
        var builtHelpDir = ResolveBuiltDesktopHelpDirectory(repoRoot);

        foreach (var fileName in new[] { "using-okf-todo.md", "okf-layer.md", "mcp-server.md" })
        {
            var canonicalBytes = await File.ReadAllBytesAsync(Path.Combine(canonicalHelpDir, fileName));
            var builtBytes = await File.ReadAllBytesAsync(Path.Combine(builtHelpDir, fileName));
            Assert.Equal(canonicalBytes, builtBytes);
        }

        var usingGuide = await File.ReadAllTextAsync(Path.Combine(canonicalHelpDir, "using-okf-todo.md"));
        Assert.Contains("Use **Sort ascending** or **Sort descending**", usingGuide, StringComparison.Ordinal);

        var mcpGuide = await File.ReadAllTextAsync(Path.Combine(canonicalHelpDir, "mcp-server.md"));
        Assert.Contains("administer lookup definitions or tags", mcpGuide, StringComparison.Ordinal);
        Assert.Contains("inline body images", mcpGuide, StringComparison.Ordinal);

        var glossary = await File.ReadAllTextAsync(Path.Combine(repoRoot, "GLOSSARY.md"));
        Assert.Contains("## TaskItem", glossary, StringComparison.Ordinal);
        Assert.Contains("## TaskList", glossary, StringComparison.Ordinal);
        Assert.Contains("## Body and BodyFormat", glossary, StringComparison.Ordinal);
        Assert.Contains("## TaskWaitingFor", glossary, StringComparison.Ordinal);
        Assert.Contains("## Timeline", glossary, StringComparison.Ordinal);
        Assert.Contains("## Trash", glossary, StringComparison.Ordinal);
        Assert.DoesNotContain("## Issue\r", glossary, StringComparison.Ordinal);
        Assert.DoesNotContain("## Issue\n", glossary, StringComparison.Ordinal);
        Assert.DoesNotContain("## BodyHtml", glossary, StringComparison.Ordinal);

        var fossFiles = new[]
        {
            Path.Combine(repoRoot, "SECURITY.md"),
            Path.Combine(repoRoot, ".github", "PULL_REQUEST_TEMPLATE.md"),
            Path.Combine(repoRoot, ".github", "ISSUE_TEMPLATE", "bug_report.md")
        };
        foreach (var path in fossFiles)
        {
            Assert.True(File.Exists(path), $"Expected repository file '{path}' to exist.");
            var content = await File.ReadAllTextAsync(path);
            Assert.False(string.IsNullOrWhiteSpace(content));
            Assert.DoesNotContain("utm_", content, StringComparison.OrdinalIgnoreCase);
        }

        var createBodyParam = typeof(TaskTools)
            .GetMethod(nameof(TaskTools.CreateAsync))!
            .GetParameters()
            .Single(parameter => parameter.Name == "body");
        var updateBodyParam = typeof(TaskTools)
            .GetMethod(nameof(TaskTools.UpdateAsync))!
            .GetParameters()
            .Single(parameter => parameter.Name == "body");

        Assert.Contains(
            "HTML or Markdown",
            createBodyParam.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty,
            StringComparison.Ordinal);
        Assert.Contains(
            "HTML or Markdown",
            updateBodyParam.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty,
            StringComparison.Ordinal);
    }

    private static async Task<(int ExitCode, string Output)> RunPowerShellSafetyCheckAsync(
        string safetyScriptPath,
        string issPath)
    {
        var command = $". '{safetyScriptPath.Replace("'", "''")}'; Assert-InstallerDoesNotManageUserDatabase -Path '{issPath.Replace("'", "''")}'";
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(command);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start powershell.exe.");
        var stdout = await process.StandardOutput.ReadToEndAsync();
        var stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, stdout + "\n" + stderr);
    }

    private static string ResolveBuiltDesktopHelpDirectory(string repoRoot)
    {
        var testOutputDir = Path.GetFullPath(AppContext.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var tfmName = Path.GetFileName(testOutputDir);
        var configDir = Path.GetDirectoryName(testOutputDir);
        var configuration = configDir is not null ? Path.GetFileName(configDir) : "Release";

        var candidate = Path.Combine(repoRoot, "Okf-Todo", "bin", configuration, tfmName, "wwwroot", "help");
        if (Directory.Exists(candidate))
        {
            return candidate;
        }

        var localCopy = Path.Combine(testOutputDir, "wwwroot", "help");
        if (Directory.Exists(localCopy))
        {
            return localCopy;
        }

        throw new DirectoryNotFoundException($"Could not locate built desktop wwwroot/help directory at '{candidate}'.");
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "AGENTS.md")) &&
                File.Exists(Path.Combine(current.FullName, "Okf-Todo", "Okf-Todo.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root from test base directory.");
    }

    private sealed class RecordingExternalLinkLauncher : IExternalLinkLauncher
    {
        public List<Uri> OpenedUris { get; } = [];

        public void Open(Uri uri) => OpenedUris.Add(uri);
    }
}
