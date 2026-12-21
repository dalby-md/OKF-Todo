using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Okf_Todo.Tests;

public sealed class InstallerMcpConfigTests
{
    [Fact]
    public async Task InnoSetupScript_WritesValidUtf8WithoutBomMcpConfigForNonAsciiUserPaths()
    {
        var repoRoot = ResolveRepoRoot();
        var issPath = Path.Combine(repoRoot, "installer", "Okf-Todo.iss");
        Assert.True(File.Exists(issPath), $"Inno Setup script was not found at {issPath}.");

        var scriptText = await File.ReadAllTextAsync(issPath);
        Assert.Contains("SaveStringsToUTF8FileWithoutBOM", scriptText, StringComparison.Ordinal);
        Assert.DoesNotContain("SaveStringToFile(ConfigPath", scriptText, StringComparison.Ordinal);
        Assert.Contains("StringChangeEx(Result, '\"', '\\\"', True);", scriptText, StringComparison.Ordinal);

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var isccPath = TryFindInnoCompiler(repoRoot);
        Assert.False(
            string.IsNullOrWhiteSpace(isccPath),
            "Expected Inno Setup compiler (ISCC.exe) to be available on Windows so WriteMcpConfig can be verified end-to-end.");

        var tempRoot = Path.Combine(Path.GetTempPath(), "Okf-Todo.InstallerTests", Guid.NewGuid().ToString("N"));
        var miniRepo = Path.Combine(tempRoot, "repo");
        var installerDir = Path.Combine(miniRepo, "installer");
        var iconDir = Path.Combine(miniRepo, "Okf-Todo", "wwwroot");
        var coreStaging = Path.Combine(miniRepo, "artifacts", "installer", "staging", "core");
        var okfStaging = Path.Combine(miniRepo, "artifacts", "installer", "staging", "okf", "todo-database");
        var integrationStaging = Path.Combine(miniRepo, "artifacts", "installer", "staging", "integration");
        var installTarget = Path.Combine(tempRoot, "Users", "Søren Æøå Kærsgaard", "AppData", "Local", "Programs", "Okf-Todo");

        try
        {
            Directory.CreateDirectory(installerDir);
            Directory.CreateDirectory(iconDir);
            Directory.CreateDirectory(coreStaging);
            Directory.CreateDirectory(okfStaging);
            Directory.CreateDirectory(integrationStaging);

            File.Copy(issPath, Path.Combine(installerDir, "Okf-Todo.iss"));
            File.Copy(Path.Combine(repoRoot, "LICENSE"), Path.Combine(miniRepo, "LICENSE"));
            File.Copy(
                Path.Combine(repoRoot, "Okf-Todo", "wwwroot", "favicon.ico"),
                Path.Combine(iconDir, "favicon.ico"));

            await File.WriteAllTextAsync(Path.Combine(coreStaging, "Okf-Todo.exe"), "stub");
            await File.WriteAllTextAsync(Path.Combine(okfStaging, "index.md"), "# OKF stub");
            await File.WriteAllTextAsync(Path.Combine(integrationStaging, "README.md"), "# Integration stub");

            using (var compile = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = isccPath!,
                    WorkingDirectory = installerDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    ArgumentList =
                    {
                        "/Q",
                        "/DAppVersion=1.0.5",
                        "/DTestNoSystemChanges=1",
                        Path.Combine(installerDir, "Okf-Todo.iss")
                    }
                }
            })
            {
                Assert.True(compile.Start());
                var stdout = compile.StandardOutput.ReadToEndAsync();
                var stderr = compile.StandardError.ReadToEndAsync();
                await compile.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
                Assert.True(
                    compile.ExitCode == 0,
                    $"ISCC.exe failed with code {compile.ExitCode}:\n{await stdout}\n{await stderr}");
            }

            var compiledSetup = Path.Combine(
                miniRepo,
                "artifacts",
                "installer",
                "Okf-Todo-1.0.5-win-x64-setup.exe");
            Assert.True(File.Exists(compiledSetup), $"Compiled setup executable not found at {compiledSetup}.");

            var installLogPath = Path.Combine(tempRoot, "inno-install.log");
            using (var install = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = compiledSetup,
                    WorkingDirectory = tempRoot,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    ArgumentList =
                    {
                        "/VERYSILENT",
                        "/SUPPRESSMSGBOXES",
                        "/NORESTART",
                        $"/LOG={installLogPath}",
                        $"/DIR={installTarget}"
                    }
                }
            })
            {
                Assert.True(install.Start());
                await install.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
                var installLog = File.Exists(installLogPath) ? await File.ReadAllTextAsync(installLogPath) : "(no log)";
                Assert.True(install.ExitCode == 0, $"Silent test install exited with {install.ExitCode}:\n{installLog}");
            }

            var mcpConfigPath = Path.Combine(installTarget, "integration", "mcp-config.json");
            Assert.True(File.Exists(mcpConfigPath), $"Expected mcp-config.json at {mcpConfigPath}.");

            var rawBytes = await File.ReadAllBytesAsync(mcpConfigPath);
            Assert.False(
                rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF,
                "mcp-config.json must be written as UTF-8 without BOM.");

            // Strict UTF-8 decoder throws DecoderFallbackException on Windows-1252 / ANSI bytes.
            var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            var jsonText = strictUtf8.GetString(rawBytes);

            using var doc = JsonDocument.Parse(jsonText);
            var okfServer = doc.RootElement
                .GetProperty("mcpServers")
                .GetProperty("okf-todo");
            var command = okfServer.GetProperty("command").GetString();
            var args = okfServer.GetProperty("args")
                .EnumerateArray()
                .Select(item => item.GetString()!)
                .ToArray();

            Assert.Equal(Path.Combine(installTarget, "Okf-Todo.exe"), command);
            Assert.Contains("Søren Æøå Kærsgaard", command, StringComparison.Ordinal);
            Assert.Equal(new[] { "--mcp" }, args);
        }
        finally
        {
            for (var attempt = 1; attempt <= 5 && Directory.Exists(tempRoot); attempt++)
            {
                try
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 5)
                {
                    Thread.Sleep(200);
                }
            }
        }
    }

    private static string ResolveRepoRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }

    private static string? TryFindInnoCompiler(string repoRoot)
    {
        var envPath = Environment.GetEnvironmentVariable("ISCC_PATH");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
        {
            return envPath;
        }

        string?[] candidates =
        [
            Path.Combine(repoRoot, "artifacts", "tools", "innosetup7", "ISCC.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Inno Setup 7", "ISCC.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Inno Setup 7", "ISCC.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Inno Setup 7", "ISCC.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Inno Setup 6", "ISCC.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Inno Setup 6", "ISCC.exe")
        ];

        return candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }
}
