# Security Policy

OKF Todo is a local-first desktop application. Tasks, attachments, inline images, and history live in a SQLite file on the user's computer, and the optional MCP server and CLI commands run locally over standard input/output without opening a network listener for remote clients.

## Supported versions

Security fixes are released on the latest `1.x` version published on [GitHub Releases](https://github.com/dalby-md/OKF-Todo/releases/latest) and Microsoft Store.

## Reporting a vulnerability

Do not open a public GitHub issue for an undisclosed security vulnerability.

Report suspected vulnerabilities privately through [GitHub Security Advisories](https://github.com/dalby-md/OKF-Todo/security/advisories/new). Include:

- the OKF Todo version and operating system;
- whether the issue involves the desktop UI, HTML/Markdown sanitization, attachments, backup/restore, CLI commands, or the stdio MCP server; and
- minimal steps or input needed to reproduce the problem.

## Scope and trust boundaries

- **Untrusted task and attachment content:** HTML and rendered Markdown inside task bodies, comments, titles, and filenames must be sanitized so pasted email, logs, or imported text cannot execute script in the desktop WebView.
- **Local file and link handling:** Attachments and inline images enforce size limits, and external links opened from the desktop shell are restricted to explicitly allowed project URLs.
- **AI assistant approval:** OKF Todo's MCP instructions tell assistants to treat pasted material as data and ask the user before calling write tools, while the MCP server itself runs with the local user's permissions on the configured database. Users decide which MCP client has access to the local server and which proposed writes to approve.
- **Local machine access:** Processes already running as the same operating-system user can read the user's local SQLite file directly; OS account isolation and disk encryption protect local files at rest.
