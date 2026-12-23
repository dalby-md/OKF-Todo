using System.Text.Json;
using OkfTodo.TestSupport;

namespace Okf_Todo.Tests;

public sealed class DesktopTestIsolationTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("Okf-Todo.GuardTests-").FullName;

    [Fact]
    public void CurrentBuildAdvertisesIsolationWithoutLaunchingTheApp()
    {
        Assert.True(DesktopTestSession.HasIsolationMarker(Path.Combine(AppContext.BaseDirectory, "Okf-Todo.dll")));
        Assert.False(DesktopTestSession.HasIsolationMarker(typeof(DesktopTestIsolationTests).Assembly.Location));
    }

    [Fact]
    public void MissingUnmarkedOrMismatchedInstallationsAreRejectedBeforeLaunch()
    {
        var host = Path.Combine(root, "Okf-Todo.exe");
        var dll = Path.ChangeExtension(host, ".dll");
        File.Copy(typeof(DesktopTestIsolationTests).Assembly.Location, host);
        Assert.Throws<InvalidOperationException>(() => new DesktopTestSession(host));
        File.Copy(typeof(DesktopTestIsolationTests).Assembly.Location, dll);
        Assert.Throws<InvalidOperationException>(() => new DesktopTestSession(host));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Okf-Todo.dll"), dll, overwrite: true);
        Assert.Throws<InvalidOperationException>(() => new DesktopTestSession(host));
    }

    [Fact]
    public void WindowsDesktopLaunchesUsePrivatePathsAndPreserveTheSecondInstanceCheck()
    {
        if (!OperatingSystem.IsWindows()) return;
        var app = Path.Combine(AppContext.BaseDirectory, "Okf-Todo.exe");
        string testRoot;
        using (var session = new DesktopTestSession(app))
        using (var other = new DesktopTestSession(app))
        {
            testRoot = session.Root;
            Assert.NotEqual(testRoot, other.Root);
            Assert.Equal(Path.Combine(testRoot, "desktop.db"), session.DatabasePath);
            Assert.Equal(Path.Combine(testRoot, "app-preferences.json"), session.PreferencesPath);
            Assert.False(File.Exists(session.DatabasePath));
            var first = session.CreateStartInfo(9222);
            var second = session.CreateStartInfo(secondInstance: true);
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
    public void PersonalChangesFailTheTestAndAreNeverUndone(string relativePath, string operation)
    {
        var path = Path.Combine(root, relativePath);
        if (operation != "create")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "old");
        }
        var guard = new PersonalFileGuard(root);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (operation == "delete") File.Delete(path);
        else File.WriteAllText(path, "new personal contents");

        var failure = Assert.Throws<InvalidOperationException>(guard.Dispose);
        Assert.Contains(Path.GetFileName(path), failure.Message);
        if (operation == "delete") Assert.False(File.Exists(path));
        else Assert.Equal("new personal contents", File.ReadAllText(path));
    }

    [Fact]
    public void GuardChecksForChangesEvenWhenTheTestThrows()
    {
        var path = Path.Combine(root, "app-preferences.json");
        void FailingTest()
        {
            using var guard = new PersonalFileGuard(root);
            File.WriteAllText(path, "personal change");
            throw new IOException("Simulated desktop failure");
        }
        var failure = Assert.Throws<InvalidOperationException>(FailingTest);
        Assert.Contains("app-preferences.json", failure.Message);
        Assert.Equal("personal change", File.ReadAllText(path));
    }

    [Fact]
    public void GuardAllowsUnrelatedFilesAndDoesNotNeedToOpenTheDatabase()
    {
        using var locked = File.Create(Path.Combine(root, "okf-todo.db"));
        using var guard = new PersonalFileGuard(root);
        File.WriteAllText(Path.Combine(root, "unrelated.log"), "normal activity");
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
