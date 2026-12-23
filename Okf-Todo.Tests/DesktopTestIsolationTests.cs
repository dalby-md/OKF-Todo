using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using OkfTodo.TestSupport;

namespace Okf_Todo.Tests;

public sealed class DesktopTestIsolationTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("Okf-Todo.GuardTests-").FullName;

    [Fact]
    public void DesktopStartupBudgetIgnoresWallClockJumpsInBothDirections()
    {
        var clock = new AdjustableClock();
        var deadline = new DesktopDeadline(TimeSpan.FromSeconds(30), clock);
        clock.UtcNow = clock.UtcNow.AddDays(1);
        clock.Elapsed += TimeSpan.FromSeconds(29);
        Assert.False(deadline.Expired);
        clock.UtcNow = clock.UtcNow.AddDays(-2);
        clock.Elapsed += TimeSpan.FromSeconds(1);
        Assert.True(deadline.Expired);
    }

    private sealed class AdjustableClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;
        public TimeSpan Elapsed { get; set; } = TimeSpan.FromMinutes(1);
        public override DateTimeOffset GetUtcNow() => UtcNow;
        public override long GetTimestamp() => Elapsed.Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    [Fact]
    public void CurrentBuildAdvertisesIsolationWithoutLaunchingTheApp()
    {
        Assert.True(DesktopTestSession.HasIsolationMarker(Path.Combine(AppContext.BaseDirectory, "Okf-Todo.dll")));
        Assert.False(DesktopTestSession.HasIsolationMarker(typeof(DesktopTestIsolationTests).Assembly.Location));
    }

    [Fact]
    public void MissingUnmarkedOrMismatchedInstallationsAreRejectedBeforeLaunch()
    {
        using var session = new DesktopTestSession();
        var host = Path.Combine(root, "Okf-Todo.exe");
        var dll = Path.ChangeExtension(host, ".dll");
        File.Copy(typeof(DesktopTestIsolationTests).Assembly.Location, host);
        Assert.Throws<InvalidOperationException>(() => session.CreateStartInfo(host));
        File.Copy(typeof(DesktopTestIsolationTests).Assembly.Location, dll);
        Assert.Throws<InvalidOperationException>(() => session.CreateStartInfo(host));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Okf-Todo.dll"), dll, overwrite: true);
        Assert.Throws<InvalidOperationException>(() => session.CreateStartInfo(host));
    }

    [Fact]
    public void DebugPortRequiresACompleteRecordInTheCurrentSession()
    {
        using var session = new DesktopTestSession();
        using var other = new DesktopTestSession();
        var data = Directory.CreateDirectory(Path.Combine(session.Root, "profile", "EBWebView"));
        var file = Path.Combine(data.FullName, "DevToolsActivePort");
        File.WriteAllText(file, "12345");
        Assert.Null(session.ReadDebugPort());
        File.WriteAllLines(file, ["65536", "/devtools/browser/session"]);
        Assert.Null(session.ReadDebugPort());
        File.WriteAllLines(file, ["12345", "/devtools/browser/session"]);
        Assert.Equal(12345, session.ReadDebugPort());
        Assert.Null(other.ReadDebugPort());
    }

    [Fact]
    public void WindowsDesktopLaunchesUsePrivatePathsAndPreserveTheSecondInstanceCheck()
    {
        if (!OperatingSystem.IsWindows()) return;
        var app = Path.Combine(AppContext.BaseDirectory, "Okf-Todo.exe");
        string testRoot;
        using (var session = new DesktopTestSession())
        using (var other = new DesktopTestSession())
        {
            testRoot = session.Root;
            Assert.NotEqual(testRoot, other.Root);
            Assert.Equal(Path.Combine(testRoot, "desktop.db"), session.DatabasePath);
            Assert.Equal(Path.Combine(testRoot, "app-preferences.json"), session.PreferencesPath);
            Assert.False(File.Exists(session.DatabasePath));
            var first = session.CreateStartInfo(app, enableDebugging: true);
            Assert.Equal("--remote-debugging-port=0", first.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"]);
            var second = session.CreateStartInfo(app, secondInstance: true);
            var args = first.ArgumentList.ToArray();
            Assert.Equal(session.DatabasePath, Photino.Okf_Todo.Program.ResolveDatabasePath(args, isOkfCommandMode: false));
            Assert.Equal(session.PreferencesPath, Photino.Okf_Todo.Program.ResolvePreferencesPath(args));
            Assert.Equal(["--database-path", session.DatabasePath, "--preferences-path", session.PreferencesPath],
                first.ArgumentList);
            Assert.Equal(["--database-path", session.DatabasePath, "--preferences-path",
                Path.Combine(testRoot, "second-instance", "prefs.json")], second.ArgumentList);
            Assert.False(Directory.Exists(session.SecondPreferencesDirectory));
            Assert.Equal(Path.Combine(testRoot, "profile"), first.Environment["WEBVIEW2_USER_DATA_FOLDER"]);
            Assert.Equal(Path.Combine(testRoot, "second-profile"), second.Environment["WEBVIEW2_USER_DATA_FOLDER"]);
            using var preferences = JsonDocument.Parse(File.ReadAllText(session.PreferencesPath));
            foreach (var name in new[] { "backupDirectory", "autoBackupDirectory" })
                Assert.Equal(Path.Combine(testRoot, "Backups"), preferences.RootElement.GetProperty(name).GetString());
        }
        Assert.False(Directory.Exists(testRoot));
    }

    [Theory]
    [InlineData("app-preferences.json", "create")]
    [InlineData("app-preferences.json", "edit")]
    [InlineData("app-preferences.json", "delete")]
    [InlineData("okf-todo.db", "edit")]
    [InlineData("okf-todo.db-wal", "create")]
    [InlineData("okf-todo.db-shm", "delete")]
    [InlineData(".okf-todo.pending-operation.json", "create")]
    [InlineData("Backups/okf-todo-daily-2026-01-01.db", "delete")]
    [InlineData("Backups/okf-todo-latest.db", "edit")]
    [InlineData("Backups/manual.db", "create")]
    public void ChangesOutsideTheSessionDoNotFailTestsOrGetRolledBack(string relativePath, string operation)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (operation != "create") File.WriteAllText(path, "old");

        string testRoot;
        using (var session = new DesktopTestSession())
        {
            testRoot = session.Root;
            File.WriteAllText(session.DatabasePath, "private data");
            if (operation == "delete") File.Delete(path);
            else File.WriteAllText(path, "personal change");
            session.VerifyStorage();
            Assert.Equal("private data", File.ReadAllText(session.DatabasePath));
        }

        Assert.False(Directory.Exists(testRoot));
        if (operation == "delete") Assert.False(File.Exists(path));
        else Assert.Equal("personal change", File.ReadAllText(path));
    }

    [Fact]
    public void FailedTestPreservesTheOriginalErrorAndConcurrentEdits()
    {
        var path = Path.Combine(root, "app-preferences.json");
        string? testRoot = null;
        void FailingTest()
        {
            using var session = new DesktopTestSession();
            testRoot = session.Root;
            File.WriteAllText(path, "personal change");
            throw new IOException("Simulated desktop failure");
        }
        var failure = Assert.Throws<IOException>(FailingTest);
        Assert.Equal("Simulated desktop failure", failure.Message);
        Assert.False(Directory.Exists(testRoot));
        Assert.Equal("personal change", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("database")]
    [InlineData("preferences")]
    [InlineData("profile")]
    [InlineData("missing")]
    [InlineData("duplicate")]
    public void RejectsMisdirectedOrAmbiguousLaunchArguments(string change)
    {
        using var session = new DesktopTestSession();
        var info = LaunchOptions(session);
        session.ValidateLaunch(info, secondInstance: false);
        switch (change)
        {
            case "database": info.ArgumentList[1] = Path.Combine(root, "okf-todo.db"); break;
            case "preferences": info.ArgumentList[3] = Path.Combine(root, "app-preferences.json"); break;
            case "profile": info.Environment["WEBVIEW2_USER_DATA_FOLDER"] = root; break;
            case "missing": info.ArgumentList.RemoveAt(3); break;
            case "duplicate": info.ArgumentList.Add("--database-path"); info.ArgumentList.Add(session.DatabasePath); break;
        }
        Assert.Throws<InvalidOperationException>(() => session.ValidateLaunch(info, secondInstance: false));
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    [Theory]
    [InlineData("backupDirectory")]
    [InlineData("autoBackupDirectory")]
    [InlineData("AutoBackupDirectory")]
    public void RejectsExternalBackupDestinationsBeforeLaunchAndAtVerification(string field)
    {
        using var session = new DesktopTestSession();
        var preferences = JsonNode.Parse(File.ReadAllText(session.PreferencesPath))!.AsObject();
        preferences[field] = root;
        File.WriteAllText(session.PreferencesPath, preferences.ToJsonString());
        var info = LaunchOptions(session);
        Assert.Throws<InvalidOperationException>(() => session.ValidateLaunch(info, secondInstance: false));
        File.WriteAllText(session.DatabasePath, "private data");
        Assert.Throws<InvalidOperationException>(() => session.VerifyStorage());
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    public void SecondWindowChecksTheSamePrivateDatabaseAndRequiresUnusedSettings()
    {
        using var session = new DesktopTestSession();
        var info = LaunchOptions(session);
        info.ArgumentList[3] = Path.Combine(session.SecondPreferencesDirectory, "prefs.json");
        info.Environment["WEBVIEW2_USER_DATA_FOLDER"] = Path.Combine(session.Root, "second-profile");
        Assert.Throws<InvalidOperationException>(() => session.ValidateLaunch(info, secondInstance: true));
        File.WriteAllText(session.DatabasePath, "private data");
        session.ValidateLaunch(info, secondInstance: true);
        Directory.CreateDirectory(session.SecondPreferencesDirectory);
        Assert.Throws<InvalidOperationException>(() => session.ValidateLaunch(info, secondInstance: true));
    }

    private static ProcessStartInfo LaunchOptions(DesktopTestSession session)
    {
        var info = new ProcessStartInfo
        {
            ArgumentList = { "--database-path", session.DatabasePath, "--preferences-path", session.PreferencesPath }
        };
        info.Environment["WEBVIEW2_USER_DATA_FOLDER"] = Path.Combine(session.Root, "profile");
        return info;
    }

    public void Dispose() => TestDirectory.Delete(root);
}
