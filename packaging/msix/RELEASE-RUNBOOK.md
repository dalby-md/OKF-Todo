# Microsoft Store release runbook

Use this runbook for every public Microsoft Store release of **OKF Todo**. The
Store package is independent of the Inno Setup installer and the locally signed
MSIX prototype.

## Fixed product information

Use the [reserved Store identity](STORE.md#reserved-store-identity) and the values
in `store-identity.psd1`. Do not change package identity values unless Partner
Center explicitly assigns replacements. The public product name is **OKF Todo**.

The identity and publisher are public package metadata, not secrets. Passwords,
Microsoft account recovery details, Partner Center session data, access tokens,
local development certificates, and generated packages must never be committed.
Generated output is kept below the ignored `artifacts` directory.

## Version rule

MSIX versions contain four numeric parts:

```text
major.minor.patch.revision
```

Use the product release version in the first three parts and keep the revision
at zero:

| Release | MSIX version |
| --- | --- |
| First alpha | `0.1.0.0` |
| Next feature or fix release | `0.1.1.0` |
| First stable release | `1.0.0.0` |

Every uploaded replacement package must have a version higher than every
previously published package for the same architecture. Never reuse or decrease
a package version. For coordinated GitHub, Inno Setup, and Store releases, if
package contents must change after upload, increment the product patch version
across every channel; for example, replace `0.2.0-alpha` / `0.2.0` / `0.2.0.0`
with `0.2.1-alpha` / `0.2.1` / `0.2.1.0`.

Keep the package name, publisher, Store ID, and execution alias in
`store-identity.psd1` unchanged. Updating within the same package family is what
lets Windows recognize a new package as an update. The display name may change
when the corresponding name is reserved in Partner Center.

## One-time prerequisites

1. Keep access to the Microsoft account that owns the Partner Center developer
   account. Do not put its password or recovery information in this repository.
2. Install the .NET SDK required by the solution.
3. Install the Windows App Development CLI as described in the
   [Store build prerequisites](STORE.md#build-the-store-artifact).

4. Install the Windows SDK component containing the Windows App Certification
   Kit when local certification testing is required.
5. Refresh `docs/images/okf-todo-task-workspace.png` for the current released
   workspace and confirm it contains no private task data.

The Store upload package is intentionally unsigned. Microsoft signs it after
certification, so the Store path does not require a purchased code-signing
certificate.

## Release checklist

### 1. Prepare the source

1. Choose the new four-part version and confirm it is higher than the last Store
   package version.
2. Review the changes intended for the release. Do not package unrelated or
   unfinished working-tree changes.
3. Update user-visible Help with every affected feature. Build output must
   contain exact copies of the canonical Markdown files under `docs/help`.
4. If the physical database design changed, include the reviewed EF Core
   migration and regenerate and validate the OKF database context.
5. Back up the normal user database before performing an upgrade smoke test.

### 2. Build and test

Close any open OKF Todo window, build the solution, and run the complete built-code test suite (service, MCP, Playwright browser UI, and `Category=DesktopSmoke` Photino desktop GUI tests) from the repository root:

```powershell
dotnet build -c Release
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release
```

After building and installing the candidate Windows installer, run the installed contract suite (which also verifies the installed Photino desktop window under `Category=DesktopSmoke`), as described in `Okf-Todo.InstalledContractTests/README.md`:

```powershell
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
```

Build the selected version using the [Store package build procedure](STORE.md#build-the-store-artifact).
That guide owns the build command, output location, and package identity.

For local installation and upgrade testing, follow the [MSIX prototype guide](README.md).
The prototype uses an isolated database and is not the Store artifact.

Before every public Store submission, run the Windows App Certification Kit
against the exact Store MSIX that will be uploaded. Run it from an elevated
PowerShell window (Run as administrator) in an active user session, from the
repository root:

```powershell
.\packaging\msix\test-msix-store-wack.ps1 -Version 1.0.0.0
```

The script checks that the window is elevated and that the kit and package
exist, runs the test, and writes the report and a record beside it under
`artifacts\msix-store\wack\<version>`. The record lists the MSIX version,
source commit, App Certification Kit version, test date, result, and report
path. The script exits with an error unless the result is a pass.

Treat this as a release gate: do not upload the package unless the report says
it passed. Keep the report and record under the ignored `artifacts` directory;
summarize the pass in the release or repository history. If the
test fails, preserve the report, fix the package, increment the version when
required, rebuild, and run the complete test again.

### 3. Create the Partner Center submission

1. Open the existing product in **Partner Center → Apps and games**.
2. Under **Product management → Manage app name reservations**, reserve
   **OKF Todo**. Keep the original package identity and Store ID unchanged.
3. Select **Start update** or **Create a new submission**.
4. Under **Packages**, upload the new Store `.msix` and wait until validation is
   complete. Confirm the displayed identity, architecture, and version.
5. Review **Pricing and availability**, **Properties**, **Age ratings**, and the
   privacy URL. Do not assume copied values are still current.
6. Update the **Store listing**:
   - select **OKF Todo** in the **Product name** list for every published language;
   - description and feature list match the released application;
   - **What's new in this version** describes user-visible changes;
   - use `docs/images/okf-todo-task-workspace.png` as the required current UI screenshot and confirm that it contains no private task data;
   - use `docs/images/okf-todo-store-logo.png` as the 1:1 Store logo;
   - use `docs/release-notes/v<version>.md` for the submitted version as the source for the **What's new** text;
   - check copyright, license terms, website, support contact, privacy URL, category, and pricing against the [Store listing values](STORE.md#store-listing-values), and correct any that differ.
7. Check the certification notes. They are not part of the submission: they
   are under **Supplemental info → Additional Testing Information** in the
   product's left menu, in the **Notes for Certification** box, and they stay
   from one submission to the next. The box holds the `runFullTrust`
   explanation and the certification notes from section 4; change them only
   when the app's behaviour has changed. **Submission options** has only the
   publishing choice. For a coordinated GitHub, Inno Setup, and Store launch,
   choose **Don't publish this submission until I select Publish now**. When
   the GitHub release is already out, for example for an urgent fix, choose
   **Publish this submission as soon as it passes certification**.
8. Review every section until Partner Center marks it complete, then select
   **Submit for certification**.

### 4. Explain `runFullTrust`

Keep `runFullTrust`. It is required because Photino runs OKF Todo as a packaged
Win32 desktop application outside AppContainer. It does not request
administrator elevation.

On 5 December 2026, a new submission's **Submission options** had no field for
it. The explanation is kept with the certification notes under **Supplemental
info → Additional Testing Information** (step 3.7). This is the text to keep
there:

> OKF Todo is a packaged Photino.NET Win32 app requiring runFullTrust to launch outside AppContainer. It uses only the signed-in user's standard permissions and never requests administrator elevation. Full trust supports its desktop window, localhost-only server, local SQLite data, file dialogs, attachments, backup/export, and local command-line and MCP interfaces. It installs no services or drivers, makes no machine-wide changes, and sends no task data to cloud services.

Suggested certification notes:

> No account, credentials, subscription, or external service is required. Launch OKF Todo from the Start menu and create and save a task to exercise the main workflow. File dialogs can be tested through database backup or export and attachment selection. All application functionality works locally.

### 5. While certification is running

The submitted draft is normally locked. To change a package, description, or
image before publication, either:

- cancel the submission, edit it, and submit it again; or
- allow it to finish, then create another submission.

Cancel only for a serious problem because resubmission restarts certification.
Watch the certification report and preserve the exact failure message if the
submission is rejected.

Prepare the signed Inno installer and GitHub draft using the
[coordinated release procedure](../../docs/installer-build-and-signing.md#coordinate-a-store-and-github-release).
When certification succeeds, keep the submission unpublished until that tested
GitHub draft and its Inno Setup asset are ready. Then publish the Store
submission and immediately publish the GitHub draft as **Latest**. Record both
publication times and verify both public listings.

### 6. Verify after publication

1. Wait until Partner Center reports **In the Store**.
2. Open the public Store page in a signed-out or private browser window and
   verify the title, description, screenshots, privacy link, and install button.
3. Install or update OKF Todo from Microsoft Store on a test machine or Windows
   user profile.
4. Confirm:
   - the application launches from Start;
   - the existing database and tasks remain intact after update;
   - a task can be created, edited, completed, and recovered;
   - attachments, backup/export, and offline Help work;
   - `okf-todo.exe --mcp` resolves through the execution alias and the MCP help
     and core read/write workflow work as expected.
5. Record the published MSIX version, publication date, source commit, and any
   certification notes in the release or repository history.

### 7. Update the MCP Registry entry

OKF Todo is listed in the official MCP Registry as
`io.github.dalby-md/okf-todo`. The entry is described by `server.json` in the
repository root. It has no package; it links to the dalby.md project page.

1. Set `version` in `server.json` to the released version, for example `1.0.3`.
2. From the repository root, run `mcp-publisher validate`, then
   `mcp-publisher login github` if the stored sign-in has expired, then
   `mcp-publisher publish`. Get `mcp-publisher` from the
   [modelcontextprotocol/registry releases](https://github.com/modelcontextprotocol/registry/releases)
   and check its SHA-256 against the release.
3. Confirm the new version at
   `https://registry.modelcontextprotocol.io/v0.1/servers?search=io.github.dalby-md/okf-todo`.

The registry is in preview and may reset its data; if the entry is missing,
publish it again. Also add the release to
`content/releases/okf-todo.json` in the maintainer's private DalbyWeb
repository, so the dalby.md feed and release notes page include it.

## Common update scenarios

### Change only a screenshot or Store text

Create a new Partner Center submission, edit **Store listing**, and submit it for
certification. No new MSIX and no higher package version are required for a
metadata-only update.

If another submission is already in certification, wait for it to finish or
cancel it. A published listing cannot be edited in place without a submission.

### Release application code

Build and upload a new MSIX with a higher four-part version. Store updates are
delivered within the same package family; do not change the package identity or
publisher.

### Certification fails

1. Download or copy the certification report and identify whether the failure
   concerns the package, listing, policy, privacy declaration, or restricted
   capability.
2. Fix only the reported issue and any directly related defect.
3. Re-run the build and relevant tests.
4. If package contents changed after upload, use a higher revision number.
5. Create or update the submission and include concise reproduction or reviewer
   notes explaining the correction.

Do not remove `runFullTrust` merely to avoid its review. Removing it would require
an AppContainer-oriented redesign of the Photino host, local storage, localhost
server, command interface, and MCP execution model.

### A bad update is already published

- For a limited-risk update, use gradual package rollout so the percentage can
  be increased only after verification.
- If a gradual rollout exposes a problem, halt it. Halting prevents additional
  users from receiving that package but does not downgrade users who already
  received it.
- Build a corrected package with a higher version and submit it. Do not attempt
  to publish a lower package version as a rollback.
- For a severe issue, use Partner Center availability controls to stop new
  acquisitions while preparing the corrected release. Treat this as an
  emergency measure, not a normal rollback mechanism.

Package flights can be introduced later for a known tester group. They are most
useful when the Store release process becomes frequent; they still go through
certification.

## Data-safety rules

- The database is external to the MSIX at
  `%LOCALAPPDATA%\Okf-Todo\okf-todo.db`.
- Installation, update, repair, and uninstall must never replace or delete it.
- Never add `.db`, `.sqlite`, SQLite journal/WAL files, backups, sample user data,
  credentials, or tokens to a package.
- Database replacement is allowed only through an explicit user-controlled
  restore or reset workflow.
- Database migrations move forward at application startup. Database downgrades
  are unsupported, so make a backup before testing an older application build.

## Repository and artifact boundaries

Commit:

- packaging scripts and identity configuration;
- source, migrations, canonical Help, OKF context, and release documentation;
- deliberately prepared Store artwork that contains no private information.

Do not commit:

- `artifacts` output, `.msix`, `.appx`, `.msixupload`, or `.appxupload` files;
- local development `.pfx`, `.cer`, or encrypted password artifacts;
- Partner Center exports containing secrets or session data;
- user databases, backups, logs containing private task data, or screenshots with
  private task content.

## Official references

- [Publish an update to an MSIX app](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/publish-update-to-your-app-on-store)
- [Manage and update an app](https://learn.microsoft.com/en-us/windows/apps/publish/faq/manage-and-update-your-app)
- [App package update constraints](https://learn.microsoft.com/en-us/windows/msix/app-package-updates)
- [Store submission options and restricted capabilities](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/manage-submission-options)
- [App capability declarations](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations)
- [Package flights](https://learn.microsoft.com/en-us/windows/apps/publish/package-flights)
