using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Photino.NET;

namespace Photino.Okf_Todo.Services;

public interface IBackupDestinationPicker
{
    Task<string?> PickAsync(
        string suggestedFileName,
        string? initialDirectory,
        CancellationToken cancellationToken);
}

public interface ITaskMarkdownExportDestinationPicker
{
    Task<string?> PickAsync(
        string suggestedFileName,
        string? initialDirectory,
        CancellationToken cancellationToken);
}

public interface IDatabaseRestoreSourcePicker
{
    Task<string?> PickAsync(
        string? initialDirectory,
        CancellationToken cancellationToken);
}

public interface IAutomaticBackupDirectoryPicker
{
    Task<string?> PickDirectoryAsync(
        string? initialDirectory,
        CancellationToken cancellationToken);
}

public sealed class PhotinoFileSavePicker :
    IBackupDestinationPicker,
    ITaskMarkdownExportDestinationPicker,
    IDatabaseRestoreSourcePicker,
    IAutomaticBackupDirectoryPicker
{
    private PhotinoWindow? window;

    public void Attach(PhotinoWindow photinoWindow)
    {
        window = photinoWindow;
    }

    Task<string?> IBackupDestinationPicker.PickAsync(
        string suggestedFileName,
        string? initialDirectory,
        CancellationToken cancellationToken)
    {
        return PickAsync(
            title: "Back up OKF Todo database",
            suggestedFileName,
            initialDirectory,
            filterLabel: "SQLite database",
            extensions: ["db"],
            defaultExtension: "db",
            cancellationToken);
    }

    Task<string?> ITaskMarkdownExportDestinationPicker.PickAsync(
        string suggestedFileName,
        string? initialDirectory,
        CancellationToken cancellationToken)
    {
        return PickAsync(
            title: "Export OKF Todo tasks",
            suggestedFileName,
            initialDirectory,
            filterLabel: "Markdown document",
            extensions: ["md"],
            defaultExtension: "md",
            cancellationToken);
    }

    async Task<string?> IDatabaseRestoreSourcePicker.PickAsync(
        string? initialDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var activeWindow = window
            ?? throw new InvalidOperationException("The native file dialog is not ready.");
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var defaultDirectory = !string.IsNullOrWhiteSpace(initialDirectory)
            && Directory.Exists(initialDirectory)
                ? initialDirectory
                : documentsPath;
        var selectedPath = OperatingSystem.IsWindows()
            ? await ShowWindowsOpenFileAsync(
                activeWindow.WindowHandle,
                "Restore OKF Todo database",
                defaultDirectory)
            : (await activeWindow.ShowOpenFileAsync(
                "Restore OKF Todo database",
                defaultDirectory,
                false,
                GetNonWindowsRestoreFileFilters()))
                .FirstOrDefault();

        cancellationToken.ThrowIfCancellationRequested();
        return string.IsNullOrWhiteSpace(selectedPath) ? null : selectedPath;
    }

    async Task<string?> IAutomaticBackupDirectoryPicker.PickDirectoryAsync(
        string? initialDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var activeWindow = window
            ?? throw new InvalidOperationException("The native folder dialog is not ready.");
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var defaultDirectory = !string.IsNullOrWhiteSpace(initialDirectory)
            && Directory.Exists(initialDirectory)
                ? initialDirectory
                : documentsPath;
        var selectedFolders = await activeWindow.ShowOpenFolderAsync(
            "Choose OKF Todo automatic backup folder",
            defaultDirectory,
            multiSelect: false);

        cancellationToken.ThrowIfCancellationRequested();
        var selectedFolder = selectedFolders?.FirstOrDefault();
        return string.IsNullOrWhiteSpace(selectedFolder) ? null : selectedFolder;
    }

    internal static (string Name, string[] Extensions)[] GetNonWindowsRestoreFileFilters() =>
        [
            ("SQLite database", ["db"]),
            ("All files", ["*"])
        ];

    private async Task<string?> PickAsync(
        string title,
        string suggestedFileName,
        string? initialDirectory,
        string filterLabel,
        string[] extensions,
        string defaultExtension,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var activeWindow = window
            ?? throw new InvalidOperationException("The native file dialog is not ready.");
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var defaultDirectory = !string.IsNullOrWhiteSpace(initialDirectory)
            && Directory.Exists(initialDirectory)
                ? initialDirectory
                : documentsPath;
        var selectedPath = OperatingSystem.IsWindows()
            ? await ShowWindowsSaveFileAsync(
                activeWindow.WindowHandle,
                title,
                suggestedFileName,
                defaultDirectory,
                filterLabel,
                extensions,
                defaultExtension)
            : await activeWindow.ShowSaveFileAsync(
                title,
                defaultDirectory,
                [(filterLabel, extensions)]);

        cancellationToken.ThrowIfCancellationRequested();
        return string.IsNullOrWhiteSpace(selectedPath) ? null : selectedPath;
    }

    [SupportedOSPlatform("windows")]
    private static Task<string?> ShowWindowsSaveFileAsync(
        IntPtr ownerHandle,
        string title,
        string suggestedFileName,
        string initialDirectory,
        string filterLabel,
        string[] extensions,
        string defaultExtension)
    {
        var completion = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var dialogThread = new Thread(() =>
        {
            try
            {
                completion.SetResult(ShowWindowsSaveFile(
                    ownerHandle,
                    title,
                    suggestedFileName,
                    initialDirectory,
                    filterLabel,
                    extensions,
                    defaultExtension));
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        dialogThread.SetApartmentState(ApartmentState.STA);
        dialogThread.Start();
        return completion.Task;
    }

    [SupportedOSPlatform("windows")]
    private static Task<string?> ShowWindowsOpenFileAsync(
        IntPtr ownerHandle,
        string title,
        string initialDirectory)
    {
        var completion = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var dialogThread = new Thread(() =>
        {
            try
            {
                completion.SetResult(ShowWindowsOpenFile(
                    ownerHandle,
                    title,
                    initialDirectory));
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        dialogThread.SetApartmentState(ApartmentState.STA);
        dialogThread.Start();
        return completion.Task;
    }

    [SupportedOSPlatform("windows")]
    private static string? ShowWindowsSaveFile(
        IntPtr ownerHandle,
        string title,
        string suggestedFileName,
        string initialDirectory,
        string filterLabel,
        string[] extensions,
        string defaultExtension)
    {
        const int fileBufferCharacters = 32768;
        var fileBuffer = Marshal.AllocHGlobal(fileBufferCharacters * sizeof(char));
        var extensionPattern = string.Join(
            ";",
            extensions.Select(extension => $"*.{extension.TrimStart('.')}"));
        var filterBuffer = Marshal.StringToHGlobalUni(
            $"{filterLabel} ({extensionPattern})\0{extensionPattern}\0All files (*.*)\0*.*\0\0");

        try
        {
            var suggestedFileNameCharacters = suggestedFileName.ToCharArray();
            Marshal.Copy(suggestedFileNameCharacters, 0, fileBuffer, suggestedFileNameCharacters.Length);
            Marshal.WriteInt16(fileBuffer, suggestedFileNameCharacters.Length * sizeof(char), 0);

            var dialog = new OpenFileName
            {
                StructSize = Marshal.SizeOf<OpenFileName>(),
                OwnerHandle = ownerHandle,
                Filter = filterBuffer,
                FilterIndex = 1,
                File = fileBuffer,
                MaxFile = fileBufferCharacters,
                InitialDirectory = initialDirectory,
                Title = title,
                Flags = OpenFileNameFlags.OverwritePrompt
                    | OpenFileNameFlags.PathMustExist
                    | OpenFileNameFlags.NoChangeDirectory
                    | OpenFileNameFlags.Explorer
                    | OpenFileNameFlags.EnableSizing,
                DefaultExtension = defaultExtension
            };

            if (GetSaveFileName(ref dialog))
            {
                return Marshal.PtrToStringUni(fileBuffer);
            }

            var error = CommDlgExtendedError();
            if (error == 0)
            {
                return null;
            }

            throw new Win32Exception(
                unchecked((int)error),
                $"The native save-file dialog failed with error 0x{error:X}.");
        }
        finally
        {
            Marshal.FreeHGlobal(filterBuffer);
            Marshal.FreeHGlobal(fileBuffer);
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? ShowWindowsOpenFile(
        IntPtr ownerHandle,
        string title,
        string initialDirectory)
    {
        const int fileBufferCharacters = 32768;
        var fileBuffer = Marshal.AllocHGlobal(fileBufferCharacters * sizeof(char));
        var filterBuffer = Marshal.StringToHGlobalUni(
            "SQLite database (*.db)\0*.db\0All files (*.*)\0*.*\0\0");

        try
        {
            Marshal.WriteInt16(fileBuffer, 0);
            var dialog = new OpenFileName
            {
                StructSize = Marshal.SizeOf<OpenFileName>(),
                OwnerHandle = ownerHandle,
                Filter = filterBuffer,
                FilterIndex = 1,
                File = fileBuffer,
                MaxFile = fileBufferCharacters,
                InitialDirectory = initialDirectory,
                Title = title,
                Flags = OpenFileNameFlags.FileMustExist
                    | OpenFileNameFlags.PathMustExist
                    | OpenFileNameFlags.NoChangeDirectory
                    | OpenFileNameFlags.Explorer
                    | OpenFileNameFlags.EnableSizing,
                DefaultExtension = "db"
            };

            if (GetOpenFileName(ref dialog))
            {
                return Marshal.PtrToStringUni(fileBuffer);
            }

            var error = CommDlgExtendedError();
            if (error == 0)
            {
                return null;
            }

            throw new Win32Exception(
                unchecked((int)error),
                $"The native open-file dialog failed with error 0x{error:X}.");
        }
        finally
        {
            Marshal.FreeHGlobal(filterBuffer);
            Marshal.FreeHGlobal(fileBuffer);
        }
    }

    [Flags]
    private enum OpenFileNameFlags : uint
    {
        OverwritePrompt = 0x00000002,
        NoChangeDirectory = 0x00000008,
        FileMustExist = 0x00001000,
        PathMustExist = 0x00000800,
        Explorer = 0x00080000,
        EnableSizing = 0x00800000
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int StructSize;
        public IntPtr OwnerHandle;
        public IntPtr InstanceHandle;
        public IntPtr Filter;
        public IntPtr CustomFilter;
        public int MaxCustomFilter;
        public int FilterIndex;
        public IntPtr File;
        public int MaxFile;
        public IntPtr FileTitle;
        public int MaxFileTitle;
        public string? InitialDirectory;
        public string? Title;
        public OpenFileNameFlags Flags;
        public short FileOffset;
        public short FileExtension;
        public string? DefaultExtension;
        public IntPtr CustomData;
        public IntPtr Hook;
        public string? TemplateName;
        public IntPtr Reserved;
        public int ReservedSize;
        public int FlagsExtended;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSaveFileName([In, Out] ref OpenFileName dialog);

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileName([In, Out] ref OpenFileName dialog);

    [DllImport("comdlg32.dll")]
    private static extern uint CommDlgExtendedError();
}
