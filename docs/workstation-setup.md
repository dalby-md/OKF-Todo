# Maintainer workstation setup for OKF Todo

How to prepare a Windows machine for building, testing, signing, packaging, and
releasing OKF Todo, regardless of whether you work from a terminal, Claude Code,
Codex, or Antigravity.

For assistant-specific settings, skills, and MCP servers, continue with:

- [Claude Code setup](claude-setup.md)
- [Codex setup](codex-setup.md)
- [Antigravity and Gemini setup](antigravity-setup.md)

To connect an AI assistant to OKF Todo as an end user, see
[AI assistants](ai-assistants.md) and [MCP server](help/mcp-server.md).

## 1. Build, test, and release tools

Work through every item on a new PC and tick it only after its check command
succeeds:

- [ ] **.NET 10 SDK** (or a newer SDK that includes the .NET 10 runtime), capable
  of building `net10.0` (`Okf-Todo.slnx`) and `net10.0-windows`
  (`Okf-Todo.InstalledContractTests`). Check:
  `dotnet --list-sdks`, `dotnet --list-runtimes`, and
  `dotnet build Okf-Todo.slnx -c Release`.
- [ ] **Local .NET tools**, including `dotnet-ef` for EF Core migrations. Check:
  `dotnet tool restore`.
- [ ] **Repository Git hooks**, so commits touching skills verify that
  `.claude/skills` matches `.agents/skills`. Turn them on once per clone:
  `git config core.hooksPath .githooks`. Check:
  `git config --get core.hooksPath` prints `.githooks`.
- [ ] **Microsoft Edge and WebView2.** The Playwright browser tests in
  `Okf-Todo.Tests/Ui` use Playwright's `msedge` channel (no separate Playwright
  browser download is needed), and the `Category=DesktopSmoke` Photino GUI tests
  use WebView2. Check:
  `dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release`.
- [ ] **Inno Setup 7** (or Inno Setup 6, or a path in `ISCC_PATH`), for building
  the Windows installer:
  `winget install -e --id JRSoftware.InnoSetup.7`. Check:
  `Test-Path "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe"` (or the
  per-machine path under `Program Files`).
- [ ] **SignTool and the code-signing certificate**, for signing the GitHub
  installer: `signtool.exe` from the Windows SDK and the Certum certificate
  connected through SimplySign Desktop, as described in
  [Windows installer: build, sign, and publish](installer-build-and-signing.md).
  Check (while SimplySign Desktop is connected):
  `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert` lists the certificate.
- [ ] **WinApp CLI**, for building the unsigned Microsoft Store `.msix` package
  ([Microsoft Store package and release runbook](../packaging/msix/STORE.md)):
  `winget install -e --id Microsoft.WinAppCli --source winget`. Check:
  `winapp --help`.
- [ ] **Windows App Certification Kit (WACK)** from the Windows SDK, for the
  local Store certification gate (`packaging\msix\test-msix-store-wack.ps1`).
  Check:
  `Test-Path "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"`.
- [ ] **mcp-publisher**, signed in with GitHub, for publishing `server.json` to
  the official MCP Registry from the repository root. Download it from
  [modelcontextprotocol/registry releases](https://github.com/modelcontextprotocol/registry/releases)
  and verify its SHA-256 checksum; it is normally not on `PATH`. Check:
  `& "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" --help`.
- [ ] **GitHub CLI**, signed in, for issues and releases. Check:
  `gh auth status`.
- [ ] **Node.js** and **Python 3** (`python3 --version` must print a Python
  version rather than opening Microsoft Store), for local MCP servers (`npx`),
  JavaScript syntax checks, and the OKF generator/validator scripts under
  `.agents/skills/compile-okf-context/scripts/`.

## 2. Repository instructions and skills

All coding agents share one instruction source and seven repository skills
committed in this repository:

- `AGENTS.md` holds the repository rules (`CLAUDE.md` imports it with
  `@AGENTS.md`).
- `.agents/skills` is the source of truth for repository skills (read directly
  by Codex and Antigravity).
- `.claude/skills` is a committed byte-identical copy for Claude Code. Never
  edit `.claude/skills` directly; after any change under `.agents/skills`, run
  `.\tools\sync-claude-skills.ps1` and verify with
  `.\tools\sync-claude-skills.ps1 -Check`.

| Repository skill | Purpose |
| --- | --- |
| `compile-okf-context` | Regenerate and validate `docs/okf/todo-database` after a database design change |
| `photino-diagnostics` | Diagnose build, startup, static-asset, or JS/.NET bridge failures |
| `photino-feature` | Add or change a Photino desktop feature cleanly |
| `photino-packaging` | Package, publish, and verify self-contained release payloads |
| `proofread` | Write and proofread Help, READMEs, release notes, and docs in house style |
| `release-follow-up` | Verify and update every public release destination after a version is built |
| `skill-gap-review` | Compare a completed skill run with the skill text and propose concrete fixes |

## 3. Moving personal assistant configuration to another PC

Personal instructions, user-level skills (such as `domain-modeling`, `grilling`,
`silent-breakage-audit`, and `skill-trigger-test`), memories, scheduled prompts,
and sanitized MCP configurations across Claude Code, Codex, Gemini CLI, and
Antigravity are backed up outside this repository in the maintainer's private
`C:\git\claude-config` repository (`backup.ps1`, checked by `check-backup.ps1`).
The complete cross-project skill inventory is maintained in DalbyWeb's
`docs/skills.md`.

On a new machine, clone `C:\git\claude-config` and follow its `README.md`
restore steps before running the assistant-specific checks in
[Claude Code setup](claude-setup.md), [Codex setup](codex-setup.md), and
[Antigravity and Gemini setup](antigravity-setup.md).
