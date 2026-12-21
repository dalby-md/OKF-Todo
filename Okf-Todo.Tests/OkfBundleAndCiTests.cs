using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Photino.Okf_Todo.Data;

namespace Okf_Todo.Tests;

public sealed class OkfBundleAndCiTests
{
    [Fact]
    public async Task OkfBundle_MatchesLiveMigratedSqliteSchemaAndRejectsDrift()
    {
        var repoRoot = ResolveRepoRoot();
        var bundleDirectory = Path.Combine(repoRoot, "docs", "okf", "todo-database");
        Assert.True(Directory.Exists(bundleDirectory), $"OKF bundle directory not found at {bundleDirectory}.");

        var tempDirectory = Path.Combine(Path.GetTempPath(), "Okf-Todo.OkfDriftTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        var databasePath = Path.Combine(tempDirectory, "live-migrated.db");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: false))
                .Options;
            await using (var context = new AppDbContext(options))
            {
                await context.Database.MigrateAsync();
            }

            SqliteConnection.ClearAllPools();

            // 1. Pure-C# schema check (runs even in minimal environments without Python).
            await AssertPureCSharpTableAndColumnParityAsync(databasePath, bundleDirectory);

            // 2. Execute the Python OKF validator and live schema drift checker used by CI.
            var pythonCommand = TryResolvePythonCommand();
            if (pythonCommand is not null)
            {
                var validateScript = Path.Combine(
                    repoRoot,
                    ".agents",
                    "skills",
                    "compile-okf-context",
                    "scripts",
                    "validate_okf_bundle.py");
                var driftScript = Path.Combine(
                    repoRoot,
                    ".agents",
                    "skills",
                    "compile-okf-context",
                    "scripts",
                    "check_okf_schema_drift.py");

                var validateRun = await RunPythonAsync(pythonCommand.Value, [validateScript, bundleDirectory], repoRoot);
                Assert.True(
                    validateRun.ExitCode == 0,
                    $"validate_okf_bundle.py failed ({validateRun.ExitCode}):\n{validateRun.StdOut}\n{validateRun.StdErr}");

                var driftRun = await RunPythonAsync(
                    pythonCommand.Value,
                    [driftScript, "--database", databasePath, "--bundle", bundleDirectory],
                    repoRoot);
                Assert.True(
                    driftRun.ExitCode == 0,
                    $"check_okf_schema_drift.py failed ({driftRun.ExitCode}):\n{driftRun.StdOut}\n{driftRun.StdErr}");
                Assert.Contains("OKF bundle matches live SQLite schema", driftRun.StdOut, StringComparison.Ordinal);

                // Negative test: mutating a column type and dropping an index in a copy MUST fail drift check.
                var mutatedBundle = Path.Combine(tempDirectory, "mutated-bundle");
                CopyDirectory(bundleDirectory, mutatedBundle);
                var mutatedTaskItemsPath = Path.Combine(mutatedBundle, "tables", "task-items.md");
                var originalTaskItems = await File.ReadAllTextAsync(mutatedTaskItemsPath);
                var mutatedTaskItems = originalTaskItems
                    .Replace("| `Title` | `TEXT` |", "| `Title` | `INTEGER` |", StringComparison.Ordinal)
                    .Replace("- `IX_TaskItems_TaskListId` on `TaskListId`: non-unique.", string.Empty, StringComparison.Ordinal);
                Assert.NotEqual(originalTaskItems, mutatedTaskItems);
                await File.WriteAllTextAsync(mutatedTaskItemsPath, mutatedTaskItems);

                var negativeRun = await RunPythonAsync(
                    pythonCommand.Value,
                    [driftScript, "--database", databasePath, "--bundle", mutatedBundle],
                    repoRoot);
                Assert.NotEqual(0, negativeRun.ExitCode);
                Assert.Contains("tables/task-items.md: ## Schema drift", negativeRun.StdErr, StringComparison.Ordinal);
                Assert.Contains("tables/task-items.md: ## Indexes drift", negativeRun.StdErr, StringComparison.Ordinal);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task GitHubWorkflows_CoverCrossPlatformBuildTestsAndOkfSchemaTriggers()
    {
        var repoRoot = ResolveRepoRoot();
        var ciWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "ci.yml");
        var okfWorkflowPath = Path.Combine(repoRoot, ".github", "workflows", "okf-bundle.yml");

        Assert.True(File.Exists(ciWorkflowPath), $"Expected CI workflow at {ciWorkflowPath}.");
        Assert.True(File.Exists(okfWorkflowPath), $"Expected OKF bundle workflow at {okfWorkflowPath}.");

        var ciYaml = await File.ReadAllTextAsync(ciWorkflowPath);
        Assert.Contains("ubuntu-latest", ciYaml, StringComparison.Ordinal);
        Assert.Contains("windows-latest", ciYaml, StringComparison.Ordinal);
        Assert.Contains("dotnet-version: \"10.0.x\"", ciYaml, StringComparison.Ordinal);
        Assert.Contains("Okf-Todo.slnx", ciYaml, StringComparison.Ordinal);
        Assert.Contains("Okf-Todo.Tests.csproj", ciYaml, StringComparison.Ordinal);
        Assert.Contains("Okf-Todo.InstalledContractTests.csproj", ciYaml, StringComparison.Ordinal);
        Assert.Contains("sync-claude-skills.ps1 -Check", ciYaml, StringComparison.Ordinal);

        var okfYaml = await File.ReadAllTextAsync(okfWorkflowPath);
        Assert.Contains("\"Okf-Todo/Data/**\"", okfYaml, StringComparison.Ordinal);
        Assert.Contains("\"Okf-Todo/Migrations/**\"", okfYaml, StringComparison.Ordinal);
        Assert.Contains("check_okf_schema_drift.py", okfYaml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CrossPlatformTestRunners_ResolveServerBinaryAndBrowserChannelPerPlatform()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), "Okf-Todo.CrossPlatformRunnerTests", Guid.NewGuid().ToString("N"));
        var windowsDir = Path.Combine(tempDirectory, "win");
        var linuxApphostDir = Path.Combine(tempDirectory, "linux-apphost");
        var linuxDllOnlyDir = Path.Combine(tempDirectory, "linux-dll");

        try
        {
            Directory.CreateDirectory(windowsDir);
            Directory.CreateDirectory(linuxApphostDir);
            Directory.CreateDirectory(linuxDllOnlyDir);

            await File.WriteAllTextAsync(Path.Combine(windowsDir, "Okf-Todo.exe"), "stub");
            await File.WriteAllTextAsync(Path.Combine(linuxApphostDir, "Okf-Todo"), "stub");
            await File.WriteAllTextAsync(Path.Combine(linuxApphostDir, "Okf-Todo.dll"), "stub");
            await File.WriteAllTextAsync(Path.Combine(linuxDllOnlyDir, "Okf-Todo.dll"), "stub");

            var winTarget = McpServerProcessTests.ResolveServerLaunchTarget(windowsDir, isWindows: true);
            Assert.Equal(Path.Combine(windowsDir, "Okf-Todo.exe"), winTarget.FileName);
            Assert.Empty(winTarget.PrefixArguments);

            var unixApphostTarget = McpServerProcessTests.ResolveServerLaunchTarget(linuxApphostDir, isWindows: false);
            Assert.Equal(Path.Combine(linuxApphostDir, "Okf-Todo"), unixApphostTarget.FileName);
            Assert.Empty(unixApphostTarget.PrefixArguments);

            var unixDllTarget = McpServerProcessTests.ResolveServerLaunchTarget(linuxDllOnlyDir, isWindows: false);
            Assert.Equal("dotnet", unixDllTarget.FileName);
            Assert.Equal([Path.Combine(linuxDllOnlyDir, "Okf-Todo.dll")], unixDllTarget.PrefixArguments);

            Assert.Equal("msedge", Okf_Todo.UiTests.NewTaskDialogUiTests.GetHeadlessBrowserChannel(isWindows: true));
            Assert.Null(Okf_Todo.UiTests.NewTaskDialogUiTests.GetHeadlessBrowserChannel(isWindows: false));
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    private static async Task AssertPureCSharpTableAndColumnParityAsync(string databasePath, string bundleDirectory)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        await connection.OpenAsync();

        var liveTables = new List<string>();
        await using (var tablesCmd = connection.CreateCommand())
        {
            tablesCmd.CommandText = """
                SELECT name
                FROM sqlite_master
                WHERE type = 'table'
                  AND name NOT LIKE 'sqlite_%'
                  AND name NOT LIKE '__EFMigrations%'
                ORDER BY name;
                """;
            await using var reader = await tablesCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                liveTables.Add(reader.GetString(0));
            }
        }

        Assert.NotEmpty(liveTables);
        var tablesDir = Path.Combine(bundleDirectory, "tables");
        var expectedSlugs = liveTables.Select(ToKebabSlug).OrderBy(s => s, StringComparer.Ordinal).ToArray();
        var actualSlugs = Directory.GetFiles(tablesDir, "*.md")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => !string.Equals(name, "index", StringComparison.Ordinal))
            .Select(name => name!)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(expectedSlugs, actualSlugs);

        foreach (var tableName in liveTables)
        {
            var docPath = Path.Combine(tablesDir, $"{ToKebabSlug(tableName)}.md");
            var docText = await File.ReadAllTextAsync(docPath);

            await using var colCmd = connection.CreateCommand();
            colCmd.CommandText = $"PRAGMA table_xinfo(\"{tableName.Replace("\"", "\"\"")}\");";
            await using var colReader = await colCmd.ExecuteReaderAsync();
            while (await colReader.ReadAsync())
            {
                var columnName = colReader.GetString(1);
                Assert.Contains($"| `{columnName}` |", docText, StringComparison.Ordinal);
            }
        }
    }

    private static string ToKebabSlug(string value) =>
        Regex.Replace(value, "(?<!^)(?=[A-Z])", "-").ToLowerInvariant();

    private static string ResolveRepoRoot() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static (string Executable, string[] PrefixArgs)? TryResolvePythonCommand()
    {
        (string Executable, string[] PrefixArgs)[] candidates = OperatingSystem.IsWindows()
            ? [("python", []), ("py", ["-3"])]
            : [("python3", []), ("python", [])];

        foreach (var candidate in candidates)
        {
            try
            {
                using var probe = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = candidate.Executable,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    }
                };
                foreach (var arg in candidate.PrefixArgs)
                {
                    probe.StartInfo.ArgumentList.Add(arg);
                }

                probe.StartInfo.ArgumentList.Add("--version");
                if (probe.Start() && probe.WaitForExit(5000) && probe.ExitCode == 0)
                {
                    return candidate;
                }
            }
            catch
            {
                // Try next candidate.
            }
        }

        return null;
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunPythonAsync(
        (string Executable, string[] PrefixArgs) python,
        IReadOnlyList<string> args,
        string workingDirectory)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = python.Executable,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        foreach (var prefix in python.PrefixArgs)
        {
            process.StartInfo.ArgumentList.Add(prefix);
        }

        process.StartInfo.ArgumentList.Add("-B");
        process.StartInfo.Environment["PYTHONDONTWRITEBYTECODE"] = "1";

        foreach (var arg in args)
        {
            process.StartInfo.ArgumentList.Add(arg);
        }

        Assert.True(process.Start());
        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        return (process.ExitCode, await stdOutTask, await stdErrTask);
    }

    private static void CopyDirectory(string sourceDir, string destinationDir)
    {
        Directory.CreateDirectory(destinationDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(destinationDir, Path.GetFileName(file)));
        }

        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            CopyDirectory(subDir, Path.Combine(destinationDir, Path.GetFileName(subDir)));
        }
    }
}
