# From Excel notes to a task plan

OKF Todo is a free, open-source desktop task manager for development and support work. Use an AI assistant to read existing material, propose a plan, and save the tasks you approve. Continue the work in OKF Todo with checklists, waiting information, and a Timeline of comments and changes.

**[Install on Windows](../README.md#available-for-windows-macos-and-linux)** · **[Download the example workbook](../demonstratio-kit/work-notes.xlsx)** · **[Follow the demonstration guide](../demonstratio-kit/README.md)**

## Before: six notes about two pieces of work

This example uses a fictional spreadsheet containing related actions, a repeated report, an unanswered request, and separate release work. No real customer data is involved.

| Source | Note | Context supplied in the spreadsheet |
| --- | --- | --- |
| SRC-01 | Invoice export times out | Reported after an upgrade; cause unknown. Reference DEMO-17. |
| SRC-02 | Check export logs | Logs for DEMO-17 have not been checked. |
| SRC-03 | Get a failing example from Maria | Already requested; no reply or promised date. |
| SRC-04 | Prepare release checklist | Separate work; release version, date, and owner undecided. |
| SRC-05 | Export timeout — follow up | Another note about the same DEMO-17 problem; no new failure confirmed. |
| SRC-06 | Rollback and verification steps | Include these in release preparation; deployment procedure undecided. |

Six rows do not automatically mean six tasks. Maria has been asked for an example, which does not make her the investigation owner, and a timeout reported after an upgrade does not prove the upgrade caused it.

## After: two reviewed tasks

With explicit approval, the assistant saves two structured tasks and reads them back:

### Investigate invoice export timeout (DEMO-17)

Combines SRC-01, SRC-02, SRC-03, and SRC-05, separating confirmed facts, proposed next steps, open questions, and source references:

- [ ] Check available export logs for timeout details.
- [ ] Obtain the failing example already requested from Maria.
- [ ] Reproduce and investigate the timeout when enough evidence is available.

The task records an active wait for **Maria — failing example for DEMO-17** while log inspection remains actionable, leaving cause, owner, and deadline unset.

### Prepare release checklist

Covers SRC-04 and SRC-06 separately:

- [ ] Agree the release version and deployment procedure.
- [ ] Define rollback steps.
- [ ] Define post-deployment verification steps.

Both tasks live in **Default list** with **Active** status and **Normal** priority (application defaults rather than urgency claimed by the spreadsheet). See the [expected review criteria](../demonstratio-kit/expected-outcome.md) and [sample saved-result JSON](../demonstratio-kit/evidence/saved-result.json).

## How to try the workflow

You need OKF Todo and an AI assistant that can read your chosen source format and use local tools (MCP, CLI commands, or SQLite).

1. Follow the [demo setup](../demonstratio-kit/README.md#1-open-a-separate-demonstration-database) to open an isolated demonstration database, and select **Skip** if offered sample tasks.
2. Open **Help → OKF layer → Copy prompt** (or connect MCP via **Help → MCP server → Copy configuration** pointing at the same demo database). Confirm the shown database path is your demo database, then paste the prompt into a fresh assistant session.
3. Attach `work-notes.xlsx` and ask for a proposal without saving. Review grouping, checklist items, waiting state, and assumptions.
4. Explicitly approve the final proposal, ask the assistant to save it and read back the stored tasks, and then continue working with the tasks in OKF Todo.

For an independent trial, give the assistant only `work-notes.xlsx` and the Help prompt; keep this worked summary and `expected-outcome.md` out of its context.

## What the application and assistant each do

The assistant reads and interprets your source material; OKF Todo stores your tasks locally and supplies the [OKF context](what-is-okf.md) plus structured MCP and CLI operations ([AI assistants](ai-assistants.md)).

OKF Todo has no built-in AI model and does not monitor your inbox or import spreadsheets on its own. Your SQLite database stays on your computer, while an external AI assistant may send pasted material or tool outputs to its model provider according to its privacy settings—use fictional or redacted data when testing.

## Share feedback

If you try the workflow, [open a GitHub issue](https://github.com/dalby-md/OKF-Todo/issues) noting which assistant and input format you used, whether related notes were grouped usefully, and whether missing facts were left open. Never attach your personal task database or private customer material.
