using OkfTodo.TestSupport;

namespace Okf_Todo.Tests;

public sealed class TestDirectoryTests
{
    [Fact]
    public async Task CleanupToleratesAnAlreadyDeletedDirectory()
    {
        var root = Directory.CreateTempSubdirectory("Okf-Todo.Tests-").FullName;
        await TestDirectory.DeleteAsync(root);
        TestDirectory.Delete(root);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task CleanupRetriesALockedFileAndSurfacesPersistentContention()
    {
        if (!OperatingSystem.IsWindows()) return;

        var root = Directory.CreateTempSubdirectory("Okf-Todo.Tests-").FullName;
        try
        {
            var file = Path.Combine(root, "fixture.db");
            await using var reader = File.Open(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite);
            await Assert.ThrowsAnyAsync<IOException>(() => TestDirectory.DeleteAsync(root, attempts: 2));
            Assert.True(File.Exists(file));

            var retry = TestDirectory.DeleteAsync(root);
            Assert.False(retry.IsCompleted);
            await reader.DisposeAsync();
            await retry;
            Assert.False(Directory.Exists(root));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }
}
