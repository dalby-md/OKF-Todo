namespace OkfTodo.TestSupport;

internal static class TestDirectory
{
    public static void Delete(string path) => DeleteAsync(path).GetAwaiter().GetResult();

    // WebView2, SQLite and virus scanners can hold files briefly after shutdown.
    // A persistent lock must still fail the test and identify the file.
    public static async Task DeleteAsync(string path, int attempts = 12)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException) when (!Directory.Exists(path))
            {
                return;
            }
            catch (Exception ex) when (attempt < attempts && ex is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(500).ConfigureAwait(false);
            }
        }
    }
}
