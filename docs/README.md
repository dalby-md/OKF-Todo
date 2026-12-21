# Documentation

Start with the guide for the work you want to do. Each procedure has one owner;
other pages summarize it and link there instead of keeping a second walkthrough.

| Need | Authoritative guide |
| --- | --- |
| Use the desktop application, including backup and restore | [Using OKF Todo](help/using-okf-todo.md) |
| Choose and connect an AI assistant | [AI assistants](ai-assistants.md) |
| Understand the Open Knowledge Format context layer | [What is OKF?](what-is-okf.md) |
| Set up and approve direct SQLite work | [OKF layer](help/okf-layer.md) |
| Set up MCP and browse all 40 tools | [MCP server](help/mcp-server.md) |
| Connect an assistant automatically via a reusable skill | [OKF Todo connect skill](../skills/README.md) |
| Use the `--okf-command` CLI adapter | [Command reference](okf/todo-database/references/application-command-interface.md) |
| Set up a Windows maintainer workstation | [Maintainer workstation setup](workstation-setup.md) |
| Configure Claude Code, Codex, or Antigravity for repo work | [Claude Code](claude-setup.md) · [Codex](codex-setup.md) · [Antigravity & Gemini](antigravity-setup.md) |
| Build, sign, and publish the Windows Inno Setup installer | [Windows installer](installer-build-and-signing.md) |
| Build, certify, and publish a Microsoft Store release | [Microsoft Store package and runbook](../packaging/msix/STORE.md) |
| Run automated browser and Photino desktop UI tests | [UI tests](testing/ui-tests.md) |
| Test an installed Windows build (including GUI showcase) | [Installed contract tests](../Okf-Todo.InstalledContractTests/README.md) |
| Spot-check native OS dialogs, clipboard, and multi-monitor DPI | [Manual native checks](testing/interactive-repository-check.md) |
| Find or update OKF Todo's public listings | [Where OKF Todo is listed](listings.md) |

## Product, architecture, and governance references

- [PRD](PRD.md): intended product behavior.
- [Data model](DATA_MODEL.md): database design, lookup schema, and lifecycle rules.
- [Implementation plan](IMPLEMENTATION_PLAN.md): milestone history and MCP applicability ledger.
- [OKF database bundle](okf/todo-database/index.md): navigable schema and application semantics.
- [Glossary](../GLOSSARY.md): project domain vocabulary.
- Architecture decisions: [ADR 0001 rich text storage](adr-0001-rich-text-issue-storage.md),
  [ADR 0002 automatic migrations](adr-0002-automatic-database-migrations.md), and
  [ADR 0003 installed contract tests](adr-0003-installed-contract-tests.md).
- [Screenshot gallery](screenshots.md) and [screenshot capture](images/screenshots/README.md).
- [Worked Excel-to-tasks example](source-to-plan.md) and [reproduction kit](../demonstratio-kit/README.md).
- [Release notes](release-notes/): one file per released version, used for GitHub Releases and Microsoft Store **What's new**.
- Agent workflow references: [AGENTS.md](../AGENTS.md), [domain docs](agents/domain.md),
  [issue tracker](agents/issue-tracker.md), and [triage labels](agents/triage-labels.md).
- Contributor and security policies: [CONTRIBUTING.md](../CONTRIBUTING.md),
  [SECURITY.md](../SECURITY.md), and [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## Keeping guides synchronized

The three files under `docs/help/` are the canonical sources for in-app offline
Help (`wwwroot/help`), and every new or changed capability requires an explicit
MCP applicability decision. Follow the Help synchronization and MCP parity rules
in [AGENTS.md](../AGENTS.md).
