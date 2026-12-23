using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace OkfTodo.TestSupport;

// Shared by the built and installed suites. Never launch an unknown binary to probe its options.
internal sealed class DesktopTestSession : IDisposable
{
    private readonly string executable;
    private readonly PersonalFileGuard guard;

    public string Root { get; }
    public string DatabasePath => Path.Combine(Root, "desktop.db");
    public string PreferencesPath => Path.Combine(Root, "app-preferences.json");
    public string BackupDirectory => Path.Combine(Root, "Backups");
    public string SecondPreferencesDirectory => Path.Combine(Root, "second-instance");

    public DesktopTestSession(string executable, bool windowed = false)
    {
        this.executable = Path.GetFullPath(executable);
        RequireIsolationSupport(this.executable);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!Path.IsPathFullyQualified(local))
            throw new InvalidOperationException("Cannot locate the personal data directory.");

        Root = Directory.CreateTempSubdirectory("Okf-Todo.Desktop-").FullName;
        guard = new PersonalFileGuard(Path.Combine(local, "Okf-Todo"));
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

    public ProcessStartInfo CreateStartInfo(int? debugPort = null, bool secondInstance = false)
    {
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
        if (debugPort.HasValue)
            info.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = $"--remote-debugging-port={debugPort}";
        return info;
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
        finally
        {
            guard.Dispose();
        }
    }
}

// Compare file metadata without opening the personal database or loading private settings.
// A concurrent change is a test failure even when made by a different copy of the app.
internal sealed class PersonalFileGuard : IDisposable
{
    private readonly record struct Stamp(string Path, long Length, DateTime Created, DateTime Written);
    private readonly string directory;
    private readonly Stamp[] before;
    private readonly FileSystemWatcher? watcher;
    private string? observed;

    public PersonalFileGuard(string directory)
    {
        this.directory = directory;
        // Also catch short-lived changes, such as a preferences file replaced and then restored.
        if (Directory.Exists(directory))
        {
            watcher = new FileSystemWatcher(directory)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
            };
            watcher.Changed += (_, e) => Record(e.Name);
            watcher.Created += (_, e) => Record(e.Name);
            watcher.Deleted += (_, e) => Record(e.Name);
            watcher.Renamed += (_, e) => { Record(e.OldName); Record(e.Name); };
            watcher.Error += (_, _) => Interlocked.CompareExchange(ref observed, "file monitoring failed", null);
            watcher.EnableRaisingEvents = true;
        }
        before = Capture(directory);
    }

    private static bool Protected(string path) =>
        path.Equals("app-preferences.json", StringComparison.OrdinalIgnoreCase)
        || path.Equals(".okf-todo.pending-operation.json", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("okf-todo.db", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("Backups" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private void Record(string? path)
    {
        if (path != null && Protected(path)) Interlocked.CompareExchange(ref observed, path, null);
    }

    private static Stamp[] Capture(string root)
    {
        var folder = new DirectoryInfo(root);
        if (!folder.Exists) return [];
        var backups = new DirectoryInfo(Path.Combine(root, "Backups"));
        var files = folder.EnumerateFiles().Where(file => Protected(file.Name));
        if (backups.Exists) files = files.Concat(backups.EnumerateFiles());
        return files.OrderBy(file => file.FullName, StringComparer.Ordinal)
            .Select(file => new Stamp(file.FullName, file.Length, file.CreationTimeUtc, file.LastWriteTimeUtc))
            .ToArray();
    }

    public void Dispose()
    {
        watcher?.Dispose();
        var after = Capture(directory);
        var changed = Volatile.Read(ref observed) ?? before.Except(after).Concat(after.Except(before))
            .Select(entry => Path.GetRelativePath(directory, entry.Path)).FirstOrDefault();
        if (changed != null)
            throw new InvalidOperationException(
                $"Personal OKF Todo files changed during the desktop test ({changed}). No files were restored.");
    }
}
