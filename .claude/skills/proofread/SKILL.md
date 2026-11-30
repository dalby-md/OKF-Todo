---
name: proofread
description: Draft, rewrite, and proofread prose for OKF Todo in Søren's plain, concrete house style. Use for end-user Help, README files, release notes, documentation, listing and Store text, and promotional drafts. Applies to prose-writing and proofreading tasks, not code-only changes.
---

# Proofread

Use these rules from the first draft through final review, for new writing as well as revisions.

## Audience and voice

Make the text understandable on the first reading. For technical articles, assume an experienced developer who may not know the particular tool or specialist terminology. For end-user Help and general audiences, use the reader's task and vocabulary instead; do not assume developer knowledge.

Use a calm, direct, practical voice. In personal project announcements, write developer to developer when that fits the audience. Explain the useful outcome through a concrete example. Avoid hype, sales language, vague claims, and invented personal stories. Preserve the user's meaning, chosen language, and spelling conventions, including Danish or English. Simplify without becoming patronising.

## Draft and revise

- State the main point early. Explain what a tool is and what it does before its architecture or design philosophy.
- Name who performs each action: the person, AI assistant, application, extension, or service. Do not leave the reader to infer responsibility.
- Prefer concrete verbs: reads files, runs commands, displays a prompt, checks a value, saves a task.
- Replace abstract claims with what someone can actually do. Explain necessary jargon on first use; remove terminology that adds no precision.
- Keep connected ideas in natural paragraphs. Use short sentences where they help, and lists when steps or alternatives are easier to compare.
- Prefer one useful example over a long conceptual explanation. Do not force an example into a simple message that is already clear.
- Remove repetition, filler, and promotional superlatives. Retain qualifications that affect the reader's understanding.
- Review titles, summaries, headings, body text, and conclusions together. Correct grammar and punctuation as well as unclear explanations.
- When asked to edit, deliver the revision or update the requested file; do not stop at suggestions.

## Accuracy

Keep built-in capabilities, optional extensions, and hypothetical examples distinct. Distinguish instructions an AI is expected to follow from checks enforced by software. A written request to ask permission is not itself a technical guarantee.

Explain the actual scope of checks and protections. Blocking one tool call does not necessarily block every route to an action. State what the user must configure, review, test, or maintain.

Do not turn a preference or a positive personal experience into proof of performance, reliability, or safety. Do not invent evidence, quotations, outcomes, or the author's motivations. Label examples and untested possibilities appropriately.

Verify new or changed factual claims against relevant primary evidence: current source code and tests for implementation, or official documentation for external claims. Recheck time-sensitive facts when presenting them as current. Preserve useful sources and links. Update a sources-checked date only after actually checking those sources. Qualify unresolved claims and briefly explain material factual corrections.

## Avoid defensive boilerplate

Søren identified the following sentences from the Soup brief as AI slop he would never write:

> This is a project-reported experiment, not a result independently reproduced for this brief. The accompanying write-up is a preprint; its current listed revision is version 3, dated 13 August 2026.

During review, suggest deleting defensive boilerplate about tests, independent replication, or measurements the text never claimed to report. In the GitHub Copilot canvases brief, this included saying that the sample request was untested, that a possible benefit had no productivity measurement, and that the review had relied on documentation and demos without running a canvas. Also suggest deleting incidental source details, such as a preprint revision number, when they add no context the reader needs.

Attribute claims directly to their sources and introduce hypothetical examples as examples. Keep caveats that change how readers interpret or use a claim or tell them what to check. For example, keep the instruction to check whether a generated checklist preserves edits after reopening. Keep concrete limitations, correctness defects, and measurement conditions when they matter.

In this example, retain the preceding sentence on its own:

> The [project's paper page](https://trysoup.dev/docs/paper) reports fine-tuning Llama-3.1-8B-Instruct on a 4 GB RTX 3050 Laptop GPU, with 3.32 GB peak GPU memory.

## Examples

Abstract:
> Instructions define the process, while runtime extensions supply behaviour that prose alone cannot enforce.

Concrete:
> Instructions tell the AI how you want it to work. For example, you can write: "Ask me before running this command." An extension can add code that checks the command, shows an approval prompt and blocks that tool call if you decline.

Jargon:
> The SDK exposes agent capabilities for embedding in another application.

Practical:
> The SDK is a library for using the assistant from your own application. Your app could send it a coding task and show its responses in your interface.

Abstract:
> A small toolset does not imply a narrow execution boundary.

Concrete:
> Even with only a few tools, the AI can run shell commands that change or delete files.

## Project and channel fit

Follow the current repository's instructions and the requested document's audience. Keep project-specific publishing, Help synchronization, metadata, and build requirements in their own repository; do not transfer dalbyweb's website workflow to unrelated projects.

For OKF Todo prose, preserve exact UI labels and distinguish the assistant that interprets source material from the application that holds tasks. Explain OKF as context and MCP as an optional action bridge when relevant. Follow the repository's canonical Help and verification requirements when editing those files.

For publication-specific text, account for the destination's current authorship and content rules. Flag a restriction on generated or AI-edited text before presenting a draft as suitable for that destination. A writing request does not authorize posting, sending, or deployment.

## Final review

Read the result as someone encountering the subject for the first time: can they understand what it does, how they would use it, and what they must do themselves? Revise unclear passages with a practical explanation or example.

Deliver the finished text in the requested format. For file edits, briefly report meaningful changes, material factual corrections, relevant checks, and unresolved questions. Report publication or deployment only if it actually happened. Do not introduce tests merely to enforce a wording preference.
