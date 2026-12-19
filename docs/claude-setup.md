# Claude Code setup for OKF Todo

How to set up Claude Code, with its skills and MCP servers, for work on this
repository on Windows. This guide is for maintainers. To connect an AI assistant
to OKF Todo itself, see [AI assistants](ai-assistants.md) and the
[MCP server](help/mcp-server.md) guide.

On a new machine, work through sections 2 to 6 as a checklist. A tool can be
installed without working, so tick an item only when its check passes. The
maintainer's personal, user-level setup (the Claude app, personal skills, MCP
servers and backups) has its own checklist outside this repository.

## 1. Where things live

| What | Location |
| --- | --- |
| Repository instructions | `AGENTS.md` at the repository root |
| Repository skills | `.agents/skills/<skill-name>/SKILL.md` |
| Personal skills | `%USERPROFILE%\.claude\skills\<skill-name>\SKILL.md` |
| User-scope MCP servers | `mcpServers` in `%USERPROFILE%\.claude.json` |
| Project-scope MCP servers | `.mcp.json` at the repository root (none yet) |

## 2. Repository instructions and skills

The repository keeps its agent instructions in `AGENTS.md` and its skills in
`.agents/skills`, which is where Codex reads them. Claude Code looks for
`CLAUDE.md` and `.claude/skills` instead. Both are committed, so a fresh clone
works with no setup:

- `CLAUDE.md` contains the single line `@AGENTS.md`, which makes Claude Code
  load `AGENTS.md`.
- `.claude/skills` is a committed copy of `.agents/skills`. It uses no
  symbolic links, so it works on every clone, zip download and operating
  system.

`.agents/skills` is the source of truth. Never edit `.claude/skills` directly.
After every change under `.agents/skills`, update the copy from the repository
root:

```powershell
.\tools\sync-claude-skills.ps1
```

To check the copy without changing anything:

```powershell
.\tools\sync-claude-skills.ps1 -Check
```

Three checks catch a forgotten sync:

- The pre-commit hook `.githooks/pre-commit` runs the `-Check` on every
  commit that touches either skills folder, and also stops the commit when the
  synced copy is not staged. Git only runs it after you turn the repository's
  hooks on, once per clone: `git config core.hooksPath .githooks`. Skip it for
  one commit with `git commit --no-verify`.
- The GitHub Actions workflow `Claude skills sync`
  (`.github/workflows/claude-skills-sync.yml`) runs the `-Check` on every push
  and pull request that touches either skills folder or the script.
- The test `ClaudeSkillsCopyTests` in `Okf-Todo.Tests` fails when the copy is
  out of date, so local test runs catch it too.

The repository skills are:

| Skill | Use it for |
| --- | --- |
| `compile-okf-context` | Regenerating the OKF database bundle after a database design change |
| `photino-diagnostics` | Build, startup, asset or messaging failures in the Photino app |
| `photino-feature` | Adding or changing a desktop feature |
| `photino-packaging` | Publishing and packaging release output |
| `proofread` | Writing and proofreading Help, README files, release notes, and other prose in the house style |
| `release-follow-up` | Taking a built version through every public place that shows it: the GitHub release, the Microsoft Store, dalby.md, the MCP Registry, Glama and the listings in `docs/listings.md`. The maintainer does each publishing step |
| `skill-gap-review` | After another skill has run, comparing the run with what the skill says and proposing changes to the skill |

## 3. Personal skills used with this repository

These skills live in the maintainer's `%USERPROFILE%\.claude\skills` folder, not
in the repository. To move them to another machine, copy the whole folder:

```powershell
Copy-Item -Recurse <backup>\skills "$env:USERPROFILE\.claude\skills"
```

| Skill | What it does | Needs |
| --- | --- | --- |
| `domain-modeling` | Keeps the glossary (`GLOSSARY.md`) and ADRs in `docs` up to date | Nothing |
| `grilling` | Stress-tests a plan or design | Nothing |
| `grill-with-docs` | Grills you and writes ADRs and glossary entries as it goes. It only runs when you type `/grill-with-docs` | Nothing |
| `drawio-skill` | Editable draw.io diagrams. It only runs when you type `/drawio-skill` | Python 3, and draw.io Desktop for exports. Optionally Graphviz (`winget install -e --id Graphviz.Graphviz`) for automatic layout of large diagrams; its installer does not add `C:\Program Files\Graphviz\bin` to PATH, so add it yourself. Install the skill for Claude Code with `npx skills add Agents365-ai/drawio-skill -g --agent claude-code`; `--agent codex` installs it where only Codex looks |
| `civica-referat` | Board minutes PDF. Not related to this repository | Python 3 with `reportlab` |
| `silent-breakage-audit` | Read-only audit of the maintainer's setup: broken links and paths, copies that have drifted apart, gaps in the configuration backup and leftover files. It reports and changes nothing | This repository and DalbyWeb, cloned to `C:\git` |
| `skill-trigger-test` | Read-only test of whether each skill's description makes it start on the right requests | Nothing |

## 4. MCP servers

### OKF Todo's own MCP server

OKF Todo ships its own MCP server for reading and saving tasks. Setup and the
full tool list are in [MCP server](help/mcp-server.md).

### Connectors from the claude.ai account

These come from claude.ai through your login, not from a local config file.
Turn them on or off in claude.ai → Settings → Connectors.

- **Claude Docs**: creates and edits shared docs.
- **Library docs lookup** (`resolve-library-id`, `query-docs`): current
  documentation for libraries and frameworks such as Photino.NET and EF Core.

### Built into the Claude desktop app

You don't need to install any of these. Installing the desktop app is enough.

- **Claude_Browser**: the browser pane, which is useful for checking the UI.
- **terminal**: the Terminal panel.
- **visualize**: inline diagrams and widgets.
- **scheduled-tasks**: local scheduled tasks.

### Needs a separate install or switch

- **claude-in-chrome**: install the Claude in Chrome extension and sign in
  with the same account.
- **computer-use**: turn it on in the desktop app's settings. You need it for
  [interactive checks](testing/interactive-repository-check.md) of the native
  window.

## 5. Check the setup

- [ ] The Claude copy of the repository skills matches `.agents/skills`.
  Check: `.\tools\sync-claude-skills.ps1 -Check` prints
  `.claude\skills matches .agents\skills.`
- [ ] The repository's git hooks are on. Check: `git config --get core.hooksPath`
  prints `.githooks`; if not, run `git config core.hooksPath .githooks`.
- [ ] In a new session in the repository, `/mcp` lists the MCP servers from
  section 4 as connected. The desktop app does not put a `claude` command on
  PATH; if you install the Claude Code command-line tool, `claude mcp list`
  shows the same.
- [ ] Ask the session to list its active skills. Check: every repository skill
  from section 2 is listed. Skills added during a session appear only in the
  next one.
- [ ] For each personal skill, its own check passes, not only its folder:
  for `drawio-skill`,
  `python "$env:USERPROFILE\.claude\skills\drawio-skill\scripts\diagramctl.py" doctor --probe`,
  which should report Python as `ok` and draw.io as `available`. The skill's
  own instructions call `python3`, so also check that `python3 --version`
  prints a version rather than opening the Microsoft Store. The Python install
  manager from python.org provides `python3`; the user-level checklist
  (`%USERPROFILE%\.claude\SETUP.md`) describes the setup.

## 6. Tools for building, testing and releasing

Claude Code runs the same commands you do, so a session can only build, test or
release what the machine supports.

- [ ] **.NET SDK** that builds `net10.0` and `net10.0-windows`: .NET 10 or newer,
  with the .NET 10 runtime for running the tests. Check: `dotnet --list-sdks`
  and `dotnet --list-runtimes` show them, and
  `dotnet build Okf-Todo.slnx -c Release` succeeds.
- [ ] **Local .NET tools**, including `dotnet-ef` 10.0.16 for migrations.
  Check: `dotnet tool restore` succeeds.
- [ ] **Microsoft Edge.** The UI tests in `Okf-Todo.UiTests` drive it through
  Playwright's `msedge` channel, so no Playwright browser download is needed.
  Check: `dotnet test Okf-Todo.slnx -c Release` passes.
- [ ] **Inno Setup 7**, for the Windows installer:
  `winget install -e --id JRSoftware.InnoSetup.7`. `installer\build-installer.ps1`
  also accepts Inno Setup 6, or a path in `ISCC_PATH`. Check:
  `Test-Path "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe"`, or the
  per-machine path under Program Files.
- [ ] **SignTool and the code-signing certificate**, for a signed installer:
  the Windows SDK's `signtool.exe` and the Certum certificate through
  SimplySign Desktop, as [Windows installer: build, sign, and
  publish](installer-build-and-signing.md) describes. Check: with SimplySign
  Desktop connected,
  `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert` lists the
  certificate. It is not listed while SimplySign is disconnected.
- [ ] **WinApp CLI**, for the Microsoft Store package:
  `winget install -e --id Microsoft.WinAppCli`. Check: `winapp --help` runs.
  The Store package is unsigned on purpose; Microsoft signs it after
  certification.
- [ ] **Windows App Certification Kit**, part of the Windows SDK. Check:
  `Test-Path "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"`.
- [ ] **mcp-publisher**, for updating the MCP Registry entry after a release,
  signed in with GitHub. It is often not on PATH. Check:
  `& "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" --help`
  runs, or the same from wherever you installed it.
- [ ] **GitHub CLI**, signed in, for releases. Check: `gh auth status`.

Status checked on 11 December 2026 on the maintainer's new PC: .NET SDK
11.0.101 with the .NET 8.0.34 runtime, `dotnet tool restore`, Microsoft Edge,
Inno Setup 7.0.2, SignTool 10.0.26100.0, the App Certification Kit, WinApp CLI,
the GitHub CLI and `sync-claude-skills.ps1 -Check` were present and passed, and
the `drawio-skill` and `python3` checks passed. The local `excalidraw` MCP
server and `excalidraw-skill` were removed from Claude Code that day.
mcp-publisher v1.8.26 was installed that day from the
`modelcontextprotocol/registry` GitHub release and runs; it still needs
`mcp-publisher login github` before the next publish. The code-signing
certificate was not checked that day.
