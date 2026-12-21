# AI Assistants and OKF Todo

An AI assistant is an AI chat application that can also use tools on your
computer. Instead of only answering a question, it may be able to open files,
search folders, run programs, and save results after you approve them.

Codex, Claude Code, Gemini CLI, GitHub Copilot CLI, and OpenCode are examples.
You do not need to use one of these specific products. Any AI assistant can help
if it has the access needed for the work you want it to do.

## What can an AI assistant do for you?

Imagine that a customer sends you a long email about a production problem. You
can give the email to an AI assistant and ask it to:

- summarize what happened;
- separate confirmed facts from assumptions;
- prepare an OKF Todo task;
- suggest an investigation plan;
- draft a reply to the customer;
- show everything to you for review;
- save the approved task in OKF Todo;
- read the saved task back and confirm what was stored.

The same approach works with support transcripts, meeting notes, diagnostic
logs, deployment output, ideas, and handover notes. The assistant does the
reading and drafting. You decide what is correct and what should be saved.

## SQLite, MCP, CLI, or chat only?

Choose the access method that fits your assistant, and approve both the access
route and each proposed change (an assistant using MCP or commands should not
switch to raw SQL without your explicit approval):

[![Example of the OKF prompt and Copy prompt button](images/okf-path.png)](images/okf-path.png)

*The running app fills in exact paths for your installation.*

### MCP server (recommended when supported)

Gives the assistant structured OKF Todo tools for searching, reading, creating,
and updating tasks through the application's validation and automatic Timeline
history, without direct database file access. Open **Help → MCP server → Copy
configuration** (or give Claude Code, Codex, or Cursor the free
[`okf-todo-connect` skill](../skills/okf-todo-connect/SKILL.md) to configure and
verify it for you). See the [MCP setup guide](help/mcp-server.md#connect-it-once).

### Direct SQLite + OKF

Gives a tool-capable assistant direct SQLite read/write access guided by the
installed [OKF context](what-is-okf.md). Useful for broad queries or multi-record
analysis; because raw SQL bypasses application services, the assistant must
follow the documented schema, transactions, and integrity rules itself. Open
**Help → OKF layer → Copy prompt**; see the [OKF layer guide](help/okf-layer.md).

### OKF Todo CLI commands

Lets a terminal-capable assistant run `--okf-command` envelopes through the same
application services and history rules as the desktop UI. Start from **Help →
OKF layer**, which links to the
[application command interface](okf/todo-database/references/application-command-interface.md).

### Chat only

Works with any chat assistant that has no local tools: it analyzes your material
and drafts tasks or replies, and you paste the approved result into OKF Todo.

## Does the AI have to run locally?

No. The application containing the assistant may run on your computer while the
AI model runs on the provider's servers. In that case, the assistant can use
local tools even though the model itself is not local.

Your OKF Todo database remains on your computer. However, text or files you give
to the assistant may be sent to its model provider. Check the provider's privacy
and data controls before sharing customer emails, logs, or other sensitive
material.

## Examples of AI assistants

These are examples, not endorsements or a complete list. Products change, so
follow their current official documentation when enabling file, terminal, or
MCP access.

- [Codex](https://developers.openai.com/codex) can work with files, run approved
  tools and commands, and use MCP servers.
- [Claude Code](https://code.claude.com/docs/en/cli-usage) provides file and
  terminal tools and can connect to MCP servers.
- [Gemini CLI](https://github.com/google-gemini/gemini-cli/blob/main/docs/tools/mcp-server.md)
  works with local files and tools and supports MCP servers.
- [GitHub Copilot CLI](https://docs.github.com/en/copilot/reference/copilot-cli-reference/cli-command-reference)
  provides permission-controlled file and command access and supports
  [local MCP servers](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers).
- [OpenCode](https://opencode.ai/docs/tools) provides file and terminal tools
  with configurable permissions and supports
  [local MCP servers](https://opencode.ai/v2/docs/mcp-servers).

When considering another product, ask two simple questions:

1. Can it read files from locations I approve?
2. Can it ask before making changes and show me the saved result afterward?

If the answer is yes, it can probably work with OKF Todo.

## A safe first example

Start by asking the assistant to prepare a draft without saving anything:

```text
Read the customer email below and prepare an OKF Todo task.
Separate confirmed facts from assumptions and include an investigation plan.
Do not save anything yet. Show me the complete proposed task first.

[paste the customer email here]
```

Review the title, task body, priority, tags, and proposed actions. Correct
anything that is wrong or unclear. When the proposal is ready, approve that
specific change:

```text
I approve this proposed task. Save exactly this version in OKF Todo, then read
the saved task back and show me what was stored.
```

This creates a simple four-step habit:

1. **Draft:** the assistant prepares a proposal without changing OKF Todo.
2. **Review:** you correct facts, assumptions, and task details.
3. **Save:** you explicitly approve the exact change.
4. **Verify:** the assistant reads the saved result back.

Giving an assistant access to a file, database, command, or MCP server does not
mean that every change is approved. Access makes the tool available. Your
approval decides when and how it may be used.

## Next steps

- Start with [What is OKF?](what-is-okf.md) for a beginner-friendly explanation
  of the context layer installed with OKF Todo.
- Follow the [OKF layer guide](help/okf-layer.md) when you want the assistant to
  read the installed [OKF instructions](what-is-okf.md) and work directly with
  SQLite.
- Follow the [MCP server guide](help/mcp-server.md) when you want the assistant
  to use structured OKF Todo tools.
- Read the [application command interface](okf/todo-database/references/application-command-interface.md)
  when you want the assistant to run OKF Todo commands.
- Read [Using OKF Todo day to day](help/using-okf-todo.md) when you want to use
  the desktop application without an AI assistant.
