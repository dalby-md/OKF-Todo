# Codex setup for OKF Todo

How to set up Codex, with its skills and MCP servers, for maintainer work on
this repository on Windows.

First complete the shared build, test, signing, and release checklist in
[Maintainer workstation setup](workstation-setup.md). To connect an AI assistant
to OKF Todo as an end user, see [AI assistants](ai-assistants.md) and
[MCP server](help/mcp-server.md).

## 1. Where things live

| What | Location |
| --- | --- |
| Repository instructions | `AGENTS.md` at the repository root |
| Repository skills | `.agents/skills/<skill-name>/SKILL.md` |
| Personal instructions | `%USERPROFILE%\.codex\AGENTS.md` |
| Personal skills | `%USERPROFILE%\.agents\skills` (current location) and `%USERPROFILE%\.codex\skills` (legacy location, still read) |
| MCP servers, plugins, and trusted projects | `%USERPROFILE%\.codex\config.toml` |

## 2. Repository instructions and skills

Codex reads `AGENTS.md` and `.agents/skills` directly from the repository; see
[Maintainer workstation setup](workstation-setup.md#2-repository-instructions-and-skills)
for the seven repository skills. Whenever you edit `.agents/skills`, run
`.\tools\sync-claude-skills.ps1` so `.claude/skills` stays synchronized.

Mark the repository folder as trusted in `%USERPROFILE%\.codex\config.toml`
(matching your local directory casing), or accept the trust prompt on first
open:

```toml
[projects.'C:\git\Okf-Todo']
trust_level = "trusted"
```

## 3. Personal skills and new-machine restore

Personal instructions, rules, memories, and user-level skills in
`%USERPROFILE%\.agents\skills` and `%USERPROFILE%\.codex\skills` (such as
`domain-modeling`, `grilling`, `excalidraw-skill`, `drawio-skill`, `find-skills`,
`silent-breakage-audit`, and `skill-trigger-test`) are backed up in the
maintainer's private `C:\git\claude-config` repository. Put new personal skills
in `%USERPROFILE%\.agents\skills` rather than deprecated `.codex\skills`.

On a new machine, start Codex once so it writes its own app-managed entries in
`config.toml`, then follow `C:\git\claude-config\README.md` to restore the skill
and memory folders and merge the desired sections from
`codex\config.sanitized.toml` (never overwrite app-managed `node_repl` or
versioned desktop plugin entries from another PC).

## 4. MCP servers

These MCP servers run via `npx` (requires Node.js) in
`%USERPROFILE%\.codex\config.toml`:

```toml
[mcp_servers.excalidraw]
command = "npx"
args = ["-y", "mcp-excalidraw-server"]

[mcp_servers.excalidraw.env]
EXPRESS_SERVER_URL = "http://127.0.0.1:3000"
ENABLE_CANVAS_SYNC = "true"

[mcp_servers.context7]
command = "npx"
args = ["-y", "@upstash/context7-mcp"]

[mcp_servers.playwright]
command = "npx"
args = ["@playwright/mcp@latest"]
```

If first-run `npx` package download times out, add `startup_timeout_sec = 60`
to that server. If plain `npx` fails under the Windows Codex sandbox, invoke
Node directly (`command = "C:/Program Files/nodejs/node.exe"` with
`"C:/Program Files/nodejs/node_modules/npm/bin/npx-cli.js"` first in `args`).

For `excalidraw`, start its local canvas server on `http://127.0.0.1:3000`
before drawing (`git clone https://github.com/yctimlin/mcp_excalidraw; cd mcp_excalidraw; npm ci; npm run build`, then `$env:PORT=3000; npm run canvas`).
For OKF Todo's own MCP server, follow [MCP server](help/mcp-server.md) or run
the [`okf-todo-connect` skill](../skills/okf-todo-connect/SKILL.md).

## 5. Check the setup

Run `codex mcp list`, then start a Codex session in the repository and ask it to
list its active skills and MCP servers. Confirm all seven repository skills
appear and complete the build/test checks in
[Maintainer workstation setup](workstation-setup.md#1-build-test-and-release-tools).
