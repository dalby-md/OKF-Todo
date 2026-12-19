# Skills for OKF Todo users

This folder holds free skills for people who use OKF Todo with an AI assistant. A skill is a folder with a `SKILL.md` file that tells the assistant how to do one job. The skills that maintain this repository are in `.agents/skills` instead.

| Skill | What it does |
| --- | --- |
| [`okf-todo-connect`](okf-todo-connect/SKILL.md) | Connects OKF Todo's built-in MCP server to Claude Code, Codex, Cursor or another MCP-compatible assistant, then checks the connection with a read-only request. |

## Install a skill

Copy the skill's folder, for example `okf-todo-connect`, into your assistant's folder for personal skills:

- Claude Code: `~/.claude/skills/`
- Codex: `~/.codex/skills/` or `~/.agents/skills/`
- Other assistants: see the assistant's documentation on skills.

Then ask the assistant, for example: "Connect OKF Todo to this assistant."

The skills are covered by the repository's [MIT License](../LICENSE).
