# Microsoft Store package and release runbook

This guide covers building, certifying, and publishing the production Microsoft
Store package for **OKF Todo** (<https://apps.microsoft.com/detail/9PP5FM2933BR>).
The Store `.msix` package is separate from the [Inno Setup installer](../../docs/installer-build-and-signing.md),
while sharing the same `win-x64` application payload and external user database.

## Store identity

These values match `packaging/msix/store-identity.psd1` and Partner Center. Keep
them unchanged so Windows delivers each new submission as an in-place update:

| Property | Value |
| --- | --- |
| Store ID | `9PP5FM2933BR` |
| Package identity name | `SrenDalby.OKF-Todo` |
| Publisher | `CN=663443C5-B2D3-4685-B52C-3CBCB8B68071` |
| Publisher display name | `Søren Dalby` |
| Package family name | `SrenDalby.OKF-Todo_0h80bfdm231km` |
| Execution alias | `okf-todo.exe` |

The identity and publisher values are public package metadata. Never commit
Microsoft account credentials, recovery codes, Partner Center session data,
tokens, certificates, or generated packages; build output stays under the
gitignored `artifacts` directory.

## Store listing values

Check every Partner Center submission's **Store listing** and **Properties**
pages against these values instead of trusting values copied from the previous
submission (`winget install okf-todo` installs from the Store and surfaces
several of these fields):

| Field | Value |
| --- | --- |
| Product name | OKF Todo |
| Short title | OKF Todo |
| Description (first two paragraphs) | Turn emails, notes and spreadsheets into tasks with your own AI assistant.<br><br>OKF Todo is a free, open-source desktop task manager whose included MCP server lets Claude Code, Codex and other compatible assistants propose tasks and checklists that you approve before anything is saved. |
| Short description | Turn emails, notes and spreadsheets into tasks with your own AI assistant. OKF Todo is a free, open-source desktop task manager: assistants propose tasks and checklists, and nothing is saved until you approve. No account or subscription. |
| Copyright and trademark info | Copyright (c) 2026 Søren Dalby |
| Additional license terms | MIT License: https://github.com/dalby-md/OKF-Todo/blob/main/LICENSE |
| Website | https://github.com/dalby-md/OKF-Todo |
| Support contact | https://github.com/dalby-md/OKF-Todo/issues |
| Privacy policy URL | https://github.com/dalby-md/OKF-Todo#data-and-privacy |
| Category | Productivity |
| Pricing | Free |
| Screenshot | `docs/images/okf-todo-task-workspace.png`, with no private task data |
| Store logo (1:1) | `docs/images/okf-todo-store-logo.png` |
| What's new | The release notes for the submitted version, `docs/release-notes/v<version>.md` |

The copyright line must match `LICENSE` word for word. Public directory listings
and the release pitch are tracked in [Where OKF Todo is listed](../../docs/listings.md).

## Version rule

MSIX versions use four numeric parts (`major.minor.patch.revision`). Use the
three-part product version from `<VersionPrefix>` in `Okf-Todo/Okf-Todo.csproj`
and keep `revision` at `0` (for example, product version `1.0.5` produces Store
version `1.0.5.0`).

Every uploaded package must have a higher version than every previously
published package for the same architecture. Never reuse or lower a version.
When package contents change after upload in a coordinated GitHub, Inno Setup,
and Store release, increment the three-part patch version across all channels
(for example, `1.0.5` / `1.0.5.0` to `1.0.6` / `1.0.6.0`) rather than bumping
only the fourth MSIX part.

## Data and MCP behavior

The Store package contains application files only. `build-msix-store.ps1` fails
if any SQLite database, journal, or WAL file enters the staged payload.
Installing, updating, repairing, or uninstalling the Store app never touches
`%LOCALAPPDATA%\Okf-Todo\okf-todo.db`, so Store and Inno Setup installations
share the same external database safely.

The Store package registers the execution alias `okf-todo.exe`, and its bundled
`integration\mcp-config.json` runs `okf-todo.exe --mcp` so MCP clients never
depend on a versioned `WindowsApps` folder path.

## One-time prerequisites

1. Access to the Microsoft account that owns the Partner Center developer
   account.
2. The .NET 10 SDK (or a newer SDK with the .NET 10 runtime).
3. Microsoft's Windows App Development CLI:

   ```powershell
   winget install -e --id Microsoft.WinAppCli --source winget
   ```

4. The Windows SDK **Windows App Certification Kit** (`appcert.exe`) for local
   certification testing.

The Store upload `.msix` is intentionally unsigned; Microsoft signs it after
Store certification, so the Store build requires no code-signing certificate.

## Release checklist

### 1. Prepare the source

1. Set the new version in `Okf-Todo/Okf-Todo.csproj` (`<VersionPrefix>`),
   `server.json`, and `docs/release-notes/v<version>.md`, and confirm the
   four-part Store version (`<version>.0`) is higher than the live Store
   package.
2. Confirm the working tree contains only changes intended for the release:
   user-visible Help updates under `docs/help` match build output, any database
   schema change has a reviewed EF Core migration and regenerated OKF bundle,
   and `docs/images/okf-todo-task-workspace.png` has been refreshed with
   `docs/images/screenshots/capture.ps1` without private task data.
3. Back up your personal database before manual upgrade testing.

### 2. Build, certify, and test

1. Run the complete built-code test suite (services, SQLite, all 40 stdio MCP
   tools, Playwright browser UI, and `Category=DesktopSmoke` Photino desktop GUI
   tests; isolated test launches can run while your personal OKF Todo window is
   open):

   ```powershell
   dotnet build -c Release
   dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release
   ```

2. **Build the Store `.msix` before building the Inno Setup installer.**
   `build-msix-store.ps1` invokes `build-installer.ps1 -SkipInstallerCompile`
   to stage its payload, which empties `artifacts\installer` and would remove an
   earlier Inno Setup `.exe`. When `-Version` is omitted, the script resolves
   `<VersionPrefix>.0` from `Okf-Todo/Okf-Todo.csproj`:

   ```powershell
   .\packaging\msix\build-msix-store.ps1
   ```

   You can also pass `-Version 1.0.6.0` explicitly. The unsigned upload package
   is written to:

   ```text
   artifacts\msix-store\output\Okf-Todo-<version>.0-win-x64-store.msix
   ```

3. Run the Windows App Certification Kit against that exact Store `.msix` from
   an elevated PowerShell window (**Run as administrator**) in an active desktop
   session:

   ```powershell
   .\packaging\msix\test-msix-store-wack.ps1 -Version 1.0.6.0
   ```

   WACK installs, tests, and uninstalls the package, writes its XML report and
   summary record under `artifacts\msix-store\wack\<version>.0`, and exits with
   an error unless the result is `PASS`. Do not upload a package that has not
   passed WACK.

4. Build (and sign) the Inno Setup candidate installer following
   [installer-build-and-signing.md](../../docs/installer-build-and-signing.md),
   install it, and run the installed-product contract suite:

   ```powershell
   dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
   ```

### 3. Create the Partner Center submission

1. Open **OKF Todo** in **Partner Center → Apps and games** and select **Start
   update** (or **Create a new submission**).
2. Under **Packages**, upload `Okf-Todo-<version>.0-win-x64-store.msix`, wait
   for validation to finish, and confirm the displayed identity, architecture,
   and four-part version.
3. Check **Pricing and availability**, **Properties**, **Age ratings**, and the
   privacy policy URL.
4. Update **Store listing**:
   - confirm **OKF Todo** is selected under **Product name**;
   - paste `docs/release-notes/v<version>.md` into **What's new in this version**;
   - upload refreshed `docs/images/okf-todo-task-workspace.png` (confirming no
     private task data) and `docs/images/okf-todo-store-logo.png` when artwork
     changed;
   - verify description, short description, copyright, MIT license URL, website,
     support URL, privacy URL, category, and pricing against
     [Store listing values](#store-listing-values).
5. Check the persistent reviewer notes under **Supplemental info → Additional
   Testing Information** in the product's left menu (**Notes for
   Certification**). Update them only if application behavior changed; keep the
   `runFullTrust` and testing notes from section 4 there.
6. Under **Submission options**, choose the publishing timing:
   - for a coordinated Store and GitHub launch, select **Don't publish this
     submission until I select Publish now**;
   - when the GitHub release is already live (for example, an urgent fix),
     select **Publish this submission as soon as it passes certification**.
7. Confirm Partner Center marks every section complete, then select **Submit for
   certification**.

### 4. Explain `runFullTrust`

Keep `runFullTrust`. Photino runs OKF Todo as a packaged Win32 desktop app
outside AppContainer using the signed-in user's standard permissions, without
requesting administrator elevation.

Keep this explanation in **Supplemental info → Additional Testing Information**
(**Notes for Certification**):

> OKF Todo is a packaged Photino.NET Win32 app requiring runFullTrust to launch outside AppContainer. It uses only the signed-in user's standard permissions and never requests administrator elevation. Full trust supports its desktop window, localhost-only server, local SQLite data, file dialogs, attachments, backup/export, and local command-line and MCP interfaces. It installs no services or drivers, makes no machine-wide changes, and sends no task data to cloud services.

Keep these reviewer test notes below it:

> No account, credentials, subscription, or external service is required. Launch OKF Todo from the Start menu and create and save a task to exercise the main workflow. File dialogs can be tested through database backup or export and attachment selection. All application functionality works locally.

### 5. Coordinate certification and GitHub publication

A submitted Partner Center draft is locked during certification. Cancel and
resubmit only for a serious defect, because resubmission restarts certification.

While certification runs, prepare the signed Inno Setup installer and GitHub
draft release as described in
[Coordinate a Store and GitHub release](../../docs/installer-build-and-signing.md#coordinate-a-store-and-github-release).
Once certification succeeds and the GitHub draft is ready, select **Publish
now** in Partner Center and immediately publish the GitHub draft as **Latest**.

### 6. Verify after publication and complete release follow-up

1. Wait until Partner Center reports **In the Store** and check the live Store
   catalog version (the public Store web page does not display package version
   numbers).
2. Open the public Store page in a private browser window to confirm the title,
   description, screenshot, privacy link, and install button.
3. Install or update OKF Todo from Microsoft Store and confirm:
   - the app launches from Start and preserves existing tasks and database;
   - creating, editing, completing, and recovering a task works;
   - attachments, backup/export, and offline Help work;
   - `okf-todo.exe --mcp` resolves through the execution alias.
4. Follow the [`release-follow-up` skill](../../.agents/skills/release-follow-up/SKILL.md)
   and [On each release](../../docs/listings.md#on-each-release) to update and
   verify the GitHub release, `dalby.md` release notes and feed, official MCP
   Registry (`server.json`), Glama, and directory listings.

## Common update scenarios

- **Metadata or screenshot change only:** create a Partner Center submission,
  update **Store listing**, and submit for certification without uploading a new
  `.msix` or bumping the version.
- **Certification failure:** save the certification report, fix the reported
  issue, re-run tests, bump the three-part patch version across channels if
  package contents changed after upload, rebuild the Store `.msix` and WACK
  report, and resubmit with a short reviewer note. Do not remove `runFullTrust`
  to bypass review.
- **Bad update already published:** halt any gradual rollout (halting stops new
  deliveries without downgrading existing installs), or temporarily stop new
  acquisitions in Partner Center for a severe defect, then ship a fixed build
  with a higher version. Never submit a lower version as a rollback.

## Official references

- [Publish an update to an MSIX app](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/publish-update-to-your-app-on-store)
- [Manage and update an app](https://learn.microsoft.com/en-us/windows/apps/publish/faq/manage-and-update-your-app)
- [App package update constraints](https://learn.microsoft.com/en-us/windows/msix/app-package-updates)
- [Store submission options and restricted capabilities](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/manage-submission-options)
- [App capability declarations](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations)
