# Antigravity and Gemini setup for OKF Todo

How to set up Google Antigravity (desktop App, IDE, or `agy` CLI) and Gemini CLI
for maintainer work on this repository on Windows.

First complete the shared build, test, and release prerequisites in
[Maintainer workstation setup](workstation-setup.md). To connect an assistant to
OKF Todo as an end user, see [AI assistants](ai-assistants.md) and
[MCP server](help/mcp-server.md).

## 1. Where things live

| What | Location |
| --- | --- |
| Repository instructions | `AGENTS.md` at the repository root (loaded automatically) |
| Repository skills | `.agents/skills/<skill-name>/SKILL.md` (discovered automatically) |
| User plugins (skills, rules, hooks, MCP) | `%USERPROFILE%\.gemini\config\plugins\<plugin-name>\` |
| Global MCP servers (outside plugins) | `%USERPROFILE%\.gemini\config\mcp_config.json` |
| Optional loose global customizations | `%USERPROFILE%\.gemini\config\` (`skills\`, `rules\`, `agents\`, `GEMINI.md`, `AGENTS.md`, `plugins.json`, `skills.json`, `hooks.json`) |
| Scheduled automations | `%USERPROFILE%\.gemini\config\sidecars\<id>\sidecar.json` |
| Extra user skills | `%USERPROFILE%\.agents\skills\<skill-name>\SKILL.md` |
| App-managed plugin state and grants | `%USERPROFILE%\.gemini\config\config.json` (managed through the Antigravity UI; never hand-edit or commit) |
| Antigravity CLI settings | `%USERPROFILE%\.gemini\antigravity-cli\settings.json` |
| Gemini CLI instructions, commands, and settings | `%USERPROFILE%\.gemini\GEMINI.md`, `commands\*.toml`, and `settings.json` |

## 2. Repository instructions and skills

Antigravity discovers `AGENTS.md` and `.agents/skills/*/SKILL.md` directly from
a fresh clone of `OKF-Todo` with no extra wrapper or sync step. Whenever you
edit a skill under `.agents/skills`, still run `.\tools\sync-claude-skills.ps1`
so Claude Code's committed `.claude/skills` copy and CI stay in sync.

## 3. Moving to another machine

Signing in with your Google account in Antigravity restores your plan, quota,
and model access, while plugins, local MCP configurations, automations, and
conversation history stay local to the PC.

The maintainer's private `C:\git\claude-config` backup (`backup.ps1`) mirrors
`%USERPROFILE%\.gemini\config\plugins` (such as `migrated-settings` and
`chrome-devtools-plugin`), `sidecars`, `%USERPROFILE%\.agents\skills`, and
optional loose customizations, and writes secret-redacted copies of
`mcp_config.json` and `settings.json` (`*.sanitized.json`).

On a new Windows PC:

1. Install Antigravity (and Node.js / Python 3 from
   [Maintainer workstation setup](workstation-setup.md)), start Antigravity
   once, and sign in.
2. Restore the `gemini\` and `agents\` folders from `C:\git\claude-config` using
   the `robocopy` / `Copy-Item` commands in `C:\git\claude-config\README.md`.
   Do not copy or overwrite `%USERPROFILE%\.gemini\config\config.json` by hand.
3. Reconstruct `%USERPROFILE%\.gemini\config\mcp_config.json` and each
   `%USERPROFILE%\.gemini\config\plugins\<plugin>\mcp_config.json` from their
   `mcp_config.sanitized.json` files, filling in any `"<redacted>"` values (such
   as `EXPRESS_SERVER_URL` and `ENABLE_CANVAS_SYNC` for `excalidraw`).
4. Check executable paths in `mcp_config.json` if your Windows user profile path
   changed:
   - For OKF Todo's own MCP server, either use the username-independent
     Microsoft Store execution alias (`"command": "okf-todo.exe"`,
     `"args": ["--mcp"]`) or run the repository's
     [`okf-todo-connect` skill](../skills/okf-todo-connect/SKILL.md) to refresh
     the path for the new machine.
5. Restart Antigravity, open **Plugins** in the sidebar to confirm your plugins
   are enabled and reconnect any OAuth-backed Marketplace plugins, and re-enable
   any restored scheduled automations in the Automations view (restored sidecars
   start disabled).

*(Alternative without `claude-config`)*: If `~/.claude` and `~/.codex` are
already set up on a machine, ask Antigravity to run its built-in
`migrate-agent-settings` skill to import rules, skills, and MCP servers into
`%USERPROFILE%\.gemini\config\plugins\migrated-settings\`.

## 4. Check the setup

- [ ] Open `c:\git\Okf-Todo` in Antigravity and start a new conversation. Check
  that all seven repository skills from
  [Maintainer workstation setup](workstation-setup.md#2-repository-instructions-and-skills)
  and your personal plugin skills are available.
- [ ] Open **Additional Options (...) → MCP Servers** (or **Plugins →
  Installed**) and verify `context7`, `playwright`, and `okf-todo` (plus
  `excalidraw` when its canvas server on `http://127.0.0.1:3000` is running)
  connect cleanly.
- [ ] Run `.\tools\sync-claude-skills.ps1 -Check` and
  `dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release`.
