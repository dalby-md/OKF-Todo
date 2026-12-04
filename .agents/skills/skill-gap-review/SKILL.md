---
name: skill-gap-review
description: At the end of a run of a workflow skill, compare what actually happened with what the skill says - failed commands, missing or wrong steps, workarounds, wrong assumptions - and propose concrete wording changes to Søren, editing the skill only after his yes. Use when another skill's last step says to follow skill-gap-review, or when Søren asks whether a skill run showed gaps.
---

# Skill gap review

A skill is only as good as its last real run. This review catches what a run had to work around, while it is fresh, so the next run does not hit the same problem.

It is mastered in DalbyWeb and copied to OKF-Todo with `tools\publish-shared-skills.ps1`.

## Rules

- **Only real friction counts:** something that failed, was missing or was wrong in this run. Not style, not "could also mention", not ideas for features the run did not need.
- **Most runs have no gaps.** Then say so in one line and stop.
- **Edit only after Søren's yes.** Never commit or push.
- **Scheduled or unattended runs only report.** List the gaps in the run's report; never edit a skill.
- **Fix the source of a fact.** If the fact belongs in a runbook, a repository guide or AGENTS.md, propose the change there, and let the skill point to it rather than copy it.
- **Prose in house style:** write the new wording with the `proofread` skill.

## 1. Compare the run with the skill

Reread the skill that ran, then go through the run. Look for:

| Kind | Example from a real run |
|---|---|
| A command that failed | `mcp-publisher` not on the PATH; `server.json not found` when run outside the repository root |
| A missing step | The Store catalog check: the skill had no way to see which version went live |
| A wrong assumption | "The public Store page shows the version"; it does not |
| A workaround | Setting `ISCC_PATH` so the build finds Inno Setup |
| Something Søren had to explain or correct | "-Draft only creates the draft"; "turn it around, show me the post first" |
| Something that misled Søren | Pasted terminal output ran an old command again |
| A source that changed | A site that now sends no approval mail, a form with new fields, a new price |

Skip anything that went wrong for a reason the skill cannot help with, such as a site outage.

## 2. Report

Show Søren a short list, or "No gaps in `<skill>`." For each gap:

- **What happened:** one sentence, with the error or the observation.
- **Where:** the skill and its section, or the runbook or guide that should hold it.
- **Proposed change:** the wording to add or replace, short enough to read in place.

Then ask one question: whether to make the changes.

## 3. Edit, after his yes

1. Edit the skill's source in `.agents/skills/<name>/SKILL.md` of its repository (DalbyWeb or OKF-Todo). Keep each fix next to the step it belongs to; do not collect fixes in a "Lessons" section.
2. Run `.\tools\sync-claude-skills.ps1`, then `.\tools\sync-claude-skills.ps1 -Check`, in that repository.
3. For a shared skill listed in DalbyWeb's `tools/shared-skills.txt`, also run `.\tools\publish-shared-skills.ps1` in DalbyWeb.
4. Tell Søren which files changed in which repository. He commits and pushes.
