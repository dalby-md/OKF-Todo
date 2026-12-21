# What is OKF?

OKF stands for **Open Knowledge Format**. In OKF Todo, it is a set of linked
Markdown files that explains the application and its data to an AI assistant.

Think of OKF as a guidebook and map. The SQLite database contains your actual
tasks. The OKF files explain what that data means, how it is connected, which
rules must be followed, and where the assistant can find more detail.

You do not need to read the database schema or write SQL to use OKF. OKF Todo
finds the relevant paths and prepares a prompt that you can copy into your AI
assistant.

## Why an AI assistant needs OKF

An assistant may be able to open a SQLite database, but database access alone
does not explain the product. It may see tables, columns, IDs, and stored values
without knowing:

- what each task field means to a person using OKF Todo;
- which lookup codes are valid and which values are only display names;
- how tasks, lists, tags, relationships, comments, checklists, and attachments
  fit together;
- which changes require Timeline history;
- which application command or MCP operation is safer than a direct database
  write;
- what must be preserved when only part of a task should change.

The OKF files provide that missing context. They let the assistant start with a
small entry page and follow links only to the information needed for the current
request.

## What is installed

The OKF Todo installation includes an OKF context bundle. Its entry file is
`todo-database/index.md`. From there, an assistant can navigate to descriptions
of:

- the OKF Todo SQLite database;
- the physical tables and their columns;
- keys, relationships, and delete behavior;
- integrity and lifecycle rules;
- the supported application command interface.

In a source checkout, the same entry point is
[docs/okf/todo-database/index.md](okf/todo-database/index.md). An installed copy
uses its own installation path. You should not guess that path; the running
application reports the correct one.

## Set up OKF access

Open **Help → OKF layer → Copy prompt** in the running application to get the
exact OKF entry-file and active database paths for your installation, then
follow the **draft, review, save, verify** workflow described in
[AI Assistants and OKF Todo](ai-assistants.md) and the
[OKF layer guide](help/okf-layer.md) (or use the [MCP server](help/mcp-server.md)
for structured tool-based access).

## What OKF does not do

OKF is local Markdown documentation, not an AI model, database engine, email or
ticketing connector, autonomous import job, or security boundary. The OKF files
never transmit data or open the database on their own; your chosen AI assistant
reads them locally and may send prompts or tool outputs to its model provider
according to its privacy settings.

## Next steps

- Read [AI Assistants and OKF Todo](ai-assistants.md) to compare MCP, direct
  SQLite, CLI commands, and chat-only workflows.
- Follow the [OKF layer guide](help/okf-layer.md) for the ready-to-use prompt
  and direct SQLite guidance, or the [MCP server guide](help/mcp-server.md) for
  structured tools.
- Browse the [OKF database entry point](okf/todo-database/index.md) directly.
