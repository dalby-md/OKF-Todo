using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace OkfTodo.TestSupport;

// Shared by the built and installed suites. Never launch an unknown binary to probe its options.
internal sealed class DesktopTestSession : IDisposable
{
    private bool launched;

    public string Root { get; }
    public string DatabasePath => Path.Combine(Root, "desktop.db");
    public string PreferencesPath => Path.Combine(Root, "app-preferences.json");
    public string BackupDirectory => Path.Combine(Root, "Backups");
    public string SecondPreferencesDirectory => Path.Combine(Root, "second-instance");

    public DesktopTestSession(bool windowed = false)
    {
        Root = Directory.CreateTempSubdirectory("Okf-Todo.Desktop-").FullName;
        try
        {
            Directory.CreateDirectory(BackupDirectory);
            // Never copy preferences from the user's profile, including their custom backup destinations.
            File.WriteAllText(PreferencesPath, JsonSerializer.Serialize(new
            {
                backupDirectory = BackupDirectory,
                autoBackupDirectory = BackupDirectory,
                windowWidth = windowed ? 1480 : (int?)null,
                windowHeight = windowed ? 940 : (int?)null,
                windowIsMaximized = !windowed
            }));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public Process Start(string executable, DataReceivedEventHandler? onOutput = null,
        bool enableDebugging = false, bool secondInstance = false)
    {
        var info = CreateStartInfo(executable, enableDebugging, secondInstance);
        ValidateLaunch(info, secondInstance);
        var process = new Process { StartInfo = info };
        if (onOutput != null)
        {
            process.OutputDataReceived += onOutput;
            process.ErrorDataReceived += onOutput;
        }
        try
        {
            if (!process.Start()) throw new InvalidOperationException("Could not start the desktop test process.");
            launched = true;
            return process;
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    internal ProcessStartInfo CreateStartInfo(string executable, bool enableDebugging = false, bool secondInstance = false)
    {
        executable = Path.GetFullPath(executable);
        RequireIsolationSupport(executable);
        var preferences = secondInstance ? Path.Combine(SecondPreferencesDirectory, "prefs.json") : PreferencesPath;
        var info = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { "--database-path", DatabasePath, "--preferences-path", preferences }
        };
        info.Environment["WEBVIEW2_USER_DATA_FOLDER"] = Path.Combine(Root, secondInstance ? "second-profile" : "profile");
        if (enableDebugging)
            info.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = "--remote-debugging-port=0";
        return info;
    }

    // WebView2 owns the socket from allocation onward. Only read its port from
    // this launch's new private profile, never from a machine-wide endpoint.
    public async Task<int> WaitForDebugPortAsync(Process process)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(30))
        {
            if (process.HasExited)
                throw new InvalidOperationException($"Desktop exited with code {process.ExitCode} before WebView2 started.");
            if (ReadDebugPort() is int port) return port;
            await Task.Delay(100);
        }

        throw new TimeoutException("WebView2 did not publish DevToolsActivePort in the test profile.");
    }

    internal int? ReadDebugPort()
    {
        var profile = Path.Combine(Root, "profile");
        RejectLink(profile);
        var browserData = Path.Combine(profile, "EBWebView");
        RejectLink(browserData);
        foreach (var directory in new[] { browserData, profile })
        {
            var file = Path.Combine(directory, "DevToolsActivePort");
            RejectLink(file);
            try
            {
                if (!File.Exists(file)) continue;
                var lines = File.ReadAllLines(file);
                if (lines.Length >= 2 && lines[1].StartsWith("/devtools/browser/", StringComparison.Ordinal)
                    && int.TryParse(lines[0], out var port) && port is > 0 and <= 65535)
                    return port;
            }
            catch (IOException)
            {
                // The browser may still be writing the file.
            }
        }
        return null;
    }

    internal void ValidateLaunch(ProcessStartInfo info, bool secondInstance)
    {
        var prefs = secondInstance ? Path.Combine(SecondPreferencesDirectory, "prefs.json") : PreferencesPath;
        var profile = Path.Combine(Root, secondInstance ? "second-profile" : "profile");
        if (!info.ArgumentList.SequenceEqual(["--database-path", DatabasePath, "--preferences-path", prefs])
            || !info.Environment.TryGetValue("WEBVIEW2_USER_DATA_FOLDER", out var actual) || actual != profile)
            throw new InvalidOperationException("Desktop test paths must match this session's private paths.");

        if (secondInstance)
        {
            RejectLink(SecondPreferencesDirectory);
            if (Directory.Exists(SecondPreferencesDirectory))
                throw new InvalidOperationException("The second instance needs an unused settings directory.");
        }
        RejectLink(profile);
        VerifyStorage(requireDatabase: secondInstance);
    }

    // Only inspect files owned by this session. The user can edit live tasks throughout the run.
    public void VerifyStorage(bool requireDatabase = true)
    {
        RejectLink(Root);
        RejectLink(DatabasePath);
        RejectLink(PreferencesPath);
        RejectLink(BackupDirectory);
        if (requireDatabase && !File.Exists(DatabasePath))
            throw new InvalidOperationException("The desktop app did not create its private test database.");
        if (!Directory.Exists(BackupDirectory))
            throw new InvalidOperationException("Missing desktop test backup directory.");

        using var stream = File.Open(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var settings = JsonDocument.Parse(stream);
        foreach (var name in new[] { "backupDirectory", "autoBackupDirectory" })
        {
            var values = settings.RootElement.EnumerateObject()
                .Where(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (values.Length != 1 || values[0].Value.GetString() != BackupDirectory)
                throw new InvalidOperationException($"Desktop test {name} must point to the private backup directory.");
        }
    }

    private static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget != null)
            throw new InvalidOperationException($"Desktop test path cannot be a link: {path}");
    }

    internal static void RequireIsolationSupport(string executable)
    {
        var assembly = Path.ChangeExtension(executable, ".dll");
        if (!string.Equals(Path.GetFileName(executable), "Okf-Todo.exe", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(executable) || !File.Exists(assembly)
            || !HasIsolationMarker(assembly)
            || !MatchesProduct(executable, assembly))
        {
            throw new InvalidOperationException(
                $"Cannot verify desktop test isolation for '{executable}'. Use a matching current OKF Todo build. No desktop process was started.");
        }
    }

    private static bool MatchesProduct(string executable, string assembly)
    {
        var host = FileVersionInfo.GetVersionInfo(executable);
        return host.OriginalFilename == "Okf-Todo.dll"
            && !string.IsNullOrEmpty(host.ProductVersion)
            && host.ProductVersion == FileVersionInfo.GetVersionInfo(assembly).ProductVersion;
    }

    // Read only the published assembly metadata. The test runner never loads the product assembly.
    internal static bool HasIsolationMarker(string assembly)
    {
        using var stream = File.OpenRead(assembly);
        using var pe = new PEReader(stream);
        if (!pe.HasMetadata) return false;
        var metadata = pe.GetMetadataReader();
        var definition = metadata.GetAssemblyDefinition();
        if (metadata.GetString(definition.Name) != "Okf-Todo") return false;
        foreach (var handle in definition.GetCustomAttributes())
        {
            var attribute = metadata.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
            var parent = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference) continue;
            var type = metadata.GetTypeReference((TypeReferenceHandle)parent);
            if (metadata.GetString(type.Namespace) != "System.Reflection"
                || metadata.GetString(type.Name) != "AssemblyMetadataAttribute") continue;
            var value = metadata.GetBlobReader(attribute.Value);
            if (value.ReadUInt16() == 1 && value.ReadSerializedString() == "OkfTodo.DesktopTestIsolation")
                return value.ReadSerializedString() == "1";
        }
        return false;
    }

    public void Dispose()
    {
        try
        {
            if (launched) VerifyStorage();
        }
        finally
        {
            // WebView2 can briefly hold files after its process exits.
            for (var attempt = 1; Directory.Exists(Root); attempt++)
            {
                try
                {
                    Directory.Delete(Root, recursive: true);
                }
                catch (Exception ex) when (attempt < 12 && ex is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(500);
                }
            }
        }
    }
}
