# Microsoft Store package

This is the production Store packaging path for the reserved **OKF Todo**
product. It is independent of both the Inno Setup installer and the locally
signed MSIX feasibility prototype.

For the complete repeatable workflow—including version selection, testing,
Partner Center submission, `runFullTrust`, metadata-only changes, certification
failures, rollout recovery, and post-publication checks—use the
[Microsoft Store release runbook](RELEASE-RUNBOOK.md).

## Reserved Store identity

| Property | Value |
| --- | --- |
| Store ID | `9PP5FM2933BR` |
| Package identity name | `SrenDalby.OKF-Todo` |
| Publisher | `CN=663443C5-B2D3-4685-B52C-3CBCB8B68071` |
| Publisher display name | `Søren Dalby` |
| Package family name | `SrenDalby.OKF-Todo_0h80bfdm231km` |
| Execution alias | `okf-todo.exe` |

The package identity name and publisher are assigned by Partner Center. Do not
rename or normalize them. The user-facing Store and Start-menu name remains
**OKF Todo**.

## Store listing values

These are the agreed values for the Partner Center **Store listing** and
**Properties** pages. Check every submission against them instead of trusting
values copied from the previous one. winget shows several of them too, because
`winget install okf-todo` installs through the Store.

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

The copyright line must match `LICENSE` exactly; MIT requires that notice to stay
with every copy. The pitch and other listings are tracked in
[Where OKF Todo is listed](../../docs/listings.md).

## Build the Store artifact

Install Microsoft's lightweight Windows App Development CLI once:

```powershell
winget install -e --id Microsoft.WinAppCli --source winget
```

Then run from the repository root:

```powershell
.\packaging\msix\build-msix-store.ps1 -Version 1.0.0.0
```

The upload artifact is written to:

```text
artifacts\msix-store\output\Okf-Todo-1.0.0.0-win-x64-store.msix
```

The script deliberately does not accept a certificate and does not install the
package. The exact Partner Center identity is embedded, and the package remains
unsigned until Microsoft signs it after Store certification. Upload this `.msix`
in the product's **Packages** submission page.

Every later Store submission must use a higher four-part package version. Keep
the identity values in `store-identity.psd1` unchanged.

## Data and MCP behavior

The Store package contains application files only. Construction fails if a
SQLite database enters the payload. Install, update, repair, and uninstall do
not manage `%LOCALAPPDATA%\Okf-Todo\okf-todo.db`, so the Store and Inno builds
use the same external local-first database without replacing it.

The Store app advertises `okf-todo.exe` as a stable execution alias. Its bundled
`integration\mcp-config.json` starts `okf-todo.exe --mcp`, avoiding a versioned
WindowsApps path while retaining the complete MCP interface.

## Before submission

Follow the [release runbook's build, test, and certification gate](RELEASE-RUNBOOK.md#2-build-and-test).
It requires certification of the exact Store MSIX that will be uploaded;
a successful test of the development prototype does not validate that artifact.
Continue through the runbook for Partner Center metadata, coordinated publication,
and post-publication checks.

The reserved product page is <https://apps.microsoft.com/detail/9PP5FM2933BR>.
