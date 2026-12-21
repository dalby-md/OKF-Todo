# Claude Code setup for OKF Todo

How to set up Claude Code, with its skills and MCP servers, for maintainer work
on this repository on Windows.

First complete the shared build, test, signing, and release checklist in
[Maintainer workstation setup](workstation-setup.md). To connect an AI assistant
to OKF Todo as an end user, see [AI assistants](ai-assistants.md) and
[MCP server](help/mcp-server.md).

## 1. Where things live

| What | Location |
| --- | --- |
| Repository instructions | `CLAUDE.md` (`@AGENTS.md`) → `AGENTS.md` at the repository root |
| Repository skills (Claude copy) | `.claude/skills/<skill-name>/SKILL.md` (synced from `.agents/skills`) |
| Personal instructions & checklist | `%USERPROFILE%\.claude\CLAUDE.md` and `%USERPROFILE%\.claude\SETUP.md` |
| Personal skills | `%USERPROFILE%\.claude\skills\<skill-name>\SKILL.md` |
| User-scope MCP servers | `mcpServers` in `%USERPROFILE%\.claude.json` |
| Project-scope MCP servers | `.mcp.json` at the repository root (none committed) |

## 2. Repository instructions and skills

Claude Code reads `CLAUDE.md` (which contains `@AGENTS.md`) and `.claude/skills`
from a fresh clone with no extra setup.

`.agents/skills` is the single source of truth; `.claude/skills` is a committed
copy with no symbolic links. Never edit `.claude/skills` directly. After any
change under `.agents/skills`, run:

```powershell
.\tools\sync-claude-skills.ps1
.\tools\sync-claude-skills.ps1 -Check
```

Three safeguards enforce synchronization:

- `.githooks/pre-commit` (enabled per clone with
  `git config core.hooksPath .githooks`),
- `.github/workflows/claude-skills-sync.yml` (and `.github/workflows/ci.yml`),
- `ClaudeSkillsCopyTests` in `Okf-Todo.Tests`.

See [Maintainer workstation setup](workstation-setup.md#2-repository-instructions-and-skills)
for the list of repository skills.

## 3. Personal skills and new-machine restore

Personal skills used alongside this repository (such as `domain-modeling`,
`grilling`, `grill-with-docs`, `drawio-skill`, `silent-breakage-audit`, and
`skill-trigger-test`), project memories, and scheduled prompts live in
`%USERPROFILE%\.claude\` and are backed up in the maintainer's private
`C:\git\claude-config` repository. Follow `C:\git\claude-config\README.md` and
`%USERPROFILE%\.claude\SETUP.md` to restore them on a new PC.

## 4. MCP servers and desktop features

- **OKF Todo's own MCP server:** follow [MCP server](help/mcp-server.md) or run
  the [`okf-todo-connect` skill](../skills/okf-todo-connect/SKILL.md).
- **Connectors from your claude.ai account** (enabled under **claude.ai →
  Settings → Connectors**, not in a local file):
  - **Claude Docs** for shared documents.
  - **Library docs lookup** (`resolve-library-id`, `query-docs`) for current
    Photino.NET and EF Core documentation.
- **Built into the Claude desktop app** (no extra install): `Claude_Browser`,
  `terminal`, `visualize`, and `scheduled-tasks`.
- **Optional switches/extensions:** install the **Claude in Chrome** extension
  (`claude-in-chrome`) with the same account, and enable **computer-use** in the
  desktop app settings when running manual native window checks.

## 5. Check the setup

- [ ] `.\tools\sync-claude-skills.ps1 -Check` prints
  `.claude\skills matches .agents\skills.`
- [ ] `git config --get core.hooksPath` prints `.githooks`.
- [ ] In a new session in the repository, `/mcp` (or `claude mcp list` if the
  CLI is installed) shows your configured MCP servers connected, and asking the
  session to list its skills includes all seven repository skills.
- [ ] If `drawio-skill` is installed, `python3 --version` prints a version
  (without opening Microsoft Store) and
  `python "$env:USERPROFILE\.claude\skills\drawio-skill\scripts\diagramctl.py" doctor --probe`
  reports Python `ok` and draw.io `available`.

## 6. Tools for building, testing and releasing

Complete every check in
[Maintainer workstation setup](workstation-setup.md#1-build-test-and-release-tools),
including the .NET 10 SDK, `dotnet tool restore`, Microsoft Edge, Inno Setup,
SignTool/SimplySign, WinApp CLI, WACK,
`"$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe"`, and `gh`.
