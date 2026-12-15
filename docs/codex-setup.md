# Codex setup for OKF Todo

How to set up Codex, with its skills and MCP servers, for work on this repository
on Windows. This guide is for maintainers. To connect an AI assistant to OKF Todo
itself, see [AI assistants](ai-assistants.md) and the
[MCP server](help/mcp-server.md) guide.

## 1. Where things live

| What | Location |
| --- | --- |
| Repository instructions | `AGENTS.md` at the repository root |
| Repository skills | `.agents/skills/<skill-name>/SKILL.md` |
| Personal instructions | `%USERPROFILE%\.codex\AGENTS.md` |
| Personal skills | `%USERPROFILE%\.agents\skills` (current location) or `%USERPROFILE%\.codex\skills` (older location, still read) |
| MCP servers, plugins and trusted projects | `%USERPROFILE%\.codex\config.toml` |

## 2. Repository instructions and skills

Codex reads `AGENTS.md` and `.agents/skills` from the repository without any
setup. The repository skills are:

| Skill | Use it for |
| --- | --- |
| `compile-okf-context` | Regenerating the OKF database bundle after a database design change |
| `photino-diagnostics` | Build, startup, asset or messaging failures in the Photino app |
| `photino-feature` | Adding or changing a desktop feature |
| `photino-packaging` | Publishing and packaging release output |
| `proofread` | Writing and proofreading Help, README files, release notes, and other prose in the house style |
| `release-follow-up` | Taking a built version through every public place that shows it: the GitHub release, the Microsoft Store, dalby.md, the MCP Registry, Glama and the listings in `docs/listings.md`. The maintainer does each publishing step |
| `skill-gap-review` | After another skill has run, comparing the run with what the skill says and proposing changes to the skill |

Mark the repository as trusted, so that Codex loads its project settings. Add
this to `config.toml`, or accept the trust prompt the first time you open the
folder:

```toml
[projects.'C:\git\OKF-Todo']
trust_level = "trusted"
```

## 3. Personal skills

These skills live in the maintainer's profile, not in the repository. To move
them to another machine, copy both skill folders:

```powershell
Copy-Item -Recurse <backup>\.codex\skills "$env:USERPROFILE\.codex\skills"
```

```powershell
Copy-Item -Recurse <backup>\.agents\skills "$env:USERPROFILE\.agents\skills"
```

Codex calls `.codex\skills` the deprecated location. It still reads skills
from it, but put new skills in `.agents\skills`.

In `%USERPROFILE%\.codex\skills`:

| Skill | What it does | Needs |
| --- | --- | --- |
| `domain-modeling` | Keeps the glossary (`GLOSSARY.md`) and ADRs in `docs` up to date | Nothing |
| `grilling` | Stress-tests a plan or design | Nothing |
| `grill-with-docs` | Grills you and writes ADRs and glossary entries as it goes. It only runs when you ask for it by name | Nothing |
| `excalidraw-skill` | Draws diagrams on a live Excalidraw canvas | Node.js and the `excalidraw` MCP server (section 4) |
| `civica-referat` | Board minutes PDF. Not related to this repository | Python 3 with `reportlab` |
| `proofread` | A copy of the repository's `proofread` skill, for work in folders outside the repositories. The maintainer copies it by hand from the master in DalbyWeb | Nothing |
| `silent-breakage-audit` | Read-only audit of the maintainer's setup: broken links and paths, copies that have drifted apart, gaps in the configuration backup and leftover files. It reports and changes nothing | This repository and DalbyWeb, cloned to `C:\git` |
| `skill-trigger-test` | Read-only test of whether each skill's description makes it start on the right requests | Nothing |

In `%USERPROFILE%\.agents\skills`:

| Skill | What it does |
| --- | --- |
| `drawio-skill` | draw.io diagrams. It only runs when you ask for it by name |
| `find-skills` | Finds and installs more skills |

## 4. MCP servers

All three servers start through `npx`, so Node.js must be installed. Add them
to `%USERPROFILE%\.codex\config.toml`. This is the configuration in use on
15 December 2026:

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

`EXPRESS_SERVER_URL` is the address of the Excalidraw canvas server described
below.

If `npx` is slow the first time it runs and a server times out, add
`startup_timeout_sec = 60` to that server. If a server does not start with
plain `npx` under the Codex sandbox, call Node by its full path instead: set
`command = "C:/Program Files/nodejs/node.exe"` and put
`"C:/Program Files/nodejs/node_modules/npm/bin/npx-cli.js"` first in `args`.

| Server | Use it for |
| --- | --- |
| `excalidraw` | Diagrams through `excalidraw-skill` |
| `context7` | Current documentation for libraries such as Photino.NET, EF Core and SQLite |
| `playwright` | Driving a browser for [UI tests](testing/ui-tests.md) and checking the UI |

### Excalidraw canvas server

The `excalidraw` MCP server only talks to a canvas server, which you start
yourself before drawing. It listens on `http://127.0.0.1:3000`, which is the
address the server expects by default.

```powershell
git clone https://github.com/yctimlin/mcp_excalidraw; cd mcp_excalidraw; npm ci; npm run build
```

```powershell
$env:PORT=3000; npm run canvas
```

Then open http://127.0.0.1:3000 in a browser.

### OKF Todo's own MCP server

OKF Todo ships its own MCP server for reading and saving tasks. Setup and the
full tool list are in [MCP server](help/mcp-server.md).

### Built into the Codex desktop app

The Codex desktop app adds its own plugins and a `node_repl` MCP server
automatically: browser, Chrome, computer use, visualize, documents, PDF,
spreadsheets and presentations. Don't copy these entries from one machine's
`config.toml` to another, because their paths include the app's version
number. Installing the app sets them up, and you can turn them on or off under
`[plugins."<name>"]`.

## 5. Check the setup

```powershell
codex mcp list
```

Then start a Codex session in the repository and ask it to list its skills and
MCP servers. You should see every repository skill from the table above in that list.
