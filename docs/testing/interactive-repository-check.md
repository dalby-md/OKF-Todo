# Manual native desktop checks

Automated Playwright and CDP `DesktopSmoke` / `DesktopShowcase` suites verify UI workflows, WebView2 bridge calls, custom `app://image/<id>` rendering, and single-instance mutex scoping, while native Win32 shell integration still benefits from a quick interactive spot check before major desktop changes.

## 1. Launch an isolated desktop workspace

Run from the repository root in PowerShell. Passing both `--database-path` and `--preferences-path` isolates task data, preferences, and the single-instance mutex so your personal OKF Todo window and settings are untouched:

```powershell
dotnet build .\Okf-Todo\Okf-Todo.csproj -c Release
$checkDir = Join-Path $PWD ('artifacts\manual-check-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $checkDir -Force | Out-Null
$checkDb = Join-Path $checkDir 'okf-todo-check.db'
$checkPrefs = Join-Path $checkDir 'app-preferences.json'
dotnet run --project .\Okf-Todo\Okf-Todo.csproj -c Release --no-build -- --database-path $checkDb --preferences-path $checkPrefs
```

## 2. Native OS boundaries to check

1. **Native file dialogs (Backup, Restore, Export, Attachments):**
   - Choose **Explore with sample data** on first launch.
   - Under **Settings → Data & maintenance**, test **Create backup** (verify cancelling creates no file, then save a backup into `$checkDir`), **Change folder** for automatic backups, and **Restore from a file** (close and rerun the `dotnet run` line above to confirm the staged restore applies cleanly).
   - In the task queue, select **Export → Export Markdown** and confirm the native save picker remembers the chosen folder and writes UTF-8 Markdown.
   - Use **Add file** and attachment download on a task to verify native open/save pickers.
2. **External OS rich-text clipboard paste:**
   - Select **Export → Copy as HTML** and paste into an external rich-text application (such as Word, Outlook, or Teams) and a plain-text editor to confirm both the styled HTML table and Markdown fallback arrive intact.
3. **Multi-monitor and DPI placement:**
   - Resize and move the window on a scaled display (for example 125% or 150%), close, and relaunch with the same `$checkDb` and `$checkPrefs` to confirm window bounds stay within the monitor work area above the taskbar with the right-edge task-details scrollbar visible.
