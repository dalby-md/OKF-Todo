---
name: proofread
description: Draft, rewrite and proofread prose in Søren's plain, concrete house style for dalby.md and OKF Todo. Use for Technical Briefs, project pages, website copy, end-user Help, README files, documentation, release notes, listing and Store text, and drafts for the promotion channels in DalbyWeb's docs/promotion-log.md. Not for code-only changes, and not for social-media posts outside those channels (LinkedIn, Medium, YouTube), and not for a reader test or reader analysis of a brief, or for asking how a reader would understand it (brief-reader-test). Checking a brief yourself for jargon or hype is proofread.
---

# Proofread

## Reader and voice

- Make the text understandable on the first reading.
- Technical articles: write for a developer who may not know the particular tool or its terms. For Technical Briefs, the reader is the one described in DalbyWeb's editorial guide.
- End-user Help and general audiences: use the reader's task and vocabulary; assume no developer knowledge.
- Be calm, direct and practical; write developer to developer in project announcements when that fits. No hype, sales language, vague claims or invented personal stories.
- Keep the author's meaning, language (Danish or English) and spelling. Simplify without becoming patronising.

## Writing rules

1. State the main point early. Say what a tool is and does before its architecture or philosophy. When you introduce a part, first say what is missing without it, then what it does: "The site already has the answers. What it needs is a way to tell which one fits the question."
2. Name who performs each action: the person, the AI assistant, the application or the service.
3. Use concrete verbs and say what someone can actually do, instead of abstract claims.
4. Explain necessary jargon on first use, and cut terms that add no precision.
5. Prefer one useful example to a long explanation, but do not force one into a message that is already clear.
6. Write connected ideas as paragraphs. Use lists for steps or alternatives, and bullets only when they help scanning.
7. Cut repetition, filler and superlatives. No rhetorical questions or manufactured suspense, no "historic", "revolutionary" or "game-changing", no "only time will tell", and no stock AI phrases such as "rapidly evolving landscape", "delve into", "unlock", "harness", "seamless" or "it is important to note".
8. Review the title, summary, headings, body and conclusion together, including grammar and punctuation.
9. When asked to edit, deliver the revision or update the file; do not stop at suggestions.

## Patterns to avoid

These patterns make prose read as staged or padded. Fix them by stating the point directly, not by swapping phrases. One weak sign on its own is not a problem; look for several together.

- **"Not X but Y" contrasts** that reject a claim nobody made, including a closing "…, not …" line. Keep a contrast that corrects a real, likely misreading.
- **Closers and verdicts** that restate the paragraph: a one-line final paragraph, "Overall" or "Ultimately", or a sentence that says what the example just showed.
- **Sayings dressed as insight**, such as "the real question is" or "at its core".
- **Announcing the point** instead of making it: "Let's look at", "Here's what you need to know", "The short answer is".
- **Arguing with no one:** rebutting objections or options the text never raised, such as "This isn't about…".
- **Forced threes:** lists of three that exist for rhythm, not because there are three things.
- **Repeated openings:** several sentences in a row that start with the same subject.
- **Dashes as all-purpose connectors.** Use a full stop, comma, colon or parentheses.
- **Stacked hedges**, such as "could potentially". Hedge once, where the uncertainty is real.
- **Vague links and -ing tails:** "associated with" or "tied to" without saying how, and "highlighting…" or "reflecting…" added to a fact.
- **Inflated significance:** ordinary details called pivotal, a milestone or a sign of things to come.
- **Unnamed authority:** "experts say", "many developers". Name the source or drop the claim.
- **"Serves as", "stands as", "boasts", "features"** where "is" or "has" says it plainly.
- **A first sentence that repeats its heading.**
- **Narrating the document**, such as "The table below compares…" or "This section explains…". A sentence that settles a term for the reader, such as which name the text uses for something, is fine.

Two of these give way to other rules. Date fast-changing facts ("when checked on 1 December 2026") as the Technical Briefs editorial guide requires; that is evidence, not a disclaimer. Bold lead-ins on list items are fine where they help scanning.

Adapted from the MIT-licensed [humanizer](https://github.com/blader/humanizer) skill, which draws on Wikipedia's "Signs of AI writing".

## Honest scope

- Keep built-in features, optional extensions and hypothetical examples apart, and label examples as examples.
- A written instruction to an AI, such as "ask before running this", is not a technical guarantee. Say what software actually enforces, how far a check reaches, and what the user must configure, test or maintain.
- State the condition that makes a claim true. "The database saves a group of changes completely or not at all" is too broad if it holds only for changes between `BEGIN TRANSACTION` and `COMMIT`.
- Do not turn a preference or a good experience into proof of performance, reliability or safety. Never invent evidence, quotations, outcomes or motives.
- Check new or changed facts against current code and tests, or official documentation, and recheck time-sensitive facts. Update a "sources checked" date only after checking.
- Keep caveats that change how the reader uses a claim or tell them what to check. Cut defensive disclaimers about tests, replication or measurements the text never claimed, and incidental source details such as a preprint's revision number. Attribute a single-source claim in a short clause instead of a disclaimer, for example: "The [project's paper page](https://trysoup.dev/docs/paper) reports fine-tuning Llama-3.1-8B-Instruct on a 4 GB RTX 3050 Laptop GPU, with 3.32 GB peak GPU memory."

## Examples

- Abstract: "Instructions define the process, while runtime extensions supply behaviour that prose alone cannot enforce." Concrete: "Instructions tell the AI how you want it to work, for example 'Ask me before running this command.' An extension can add code that checks the command, shows an approval prompt and blocks it if you decline."
- Jargon: "The SDK exposes agent capabilities for embedding in another application." Practical: "The SDK is a library for using the assistant from your own application. Your app could send it a coding task and show its responses."
- Abstract: "A small toolset does not imply a narrow execution boundary." Concrete: "Even with only a few tools, the AI can run shell commands that change or delete files."

## Final review

Read the result as someone meeting the subject for the first time: what does it do, how would they use it, and what must they do themselves? Then report meaningful changes, factual corrections, checks run and open questions. Report publication or deployment only if it actually happened; a writing request never authorises posting, sending or deploying. Before calling a draft suitable for a destination, check that destination's rules on AI-generated text. Do not add tests only to enforce a wording preference.

## Repository notes

- **DalbyWeb** (the private repository behind dalby.md; these paths exist only there): Technical Briefs also follow `docs/TECHNICAL-BRIEFS-EDITORIAL-GUIDE.md`, which wins on structure, sources, disclosure and the reader. Keep public URLs stable unless a route change is requested, and after site changes follow `AGENTS.md` and run the checks in `docs/development.md`.
- **OKF-Todo:** keep exact UI labels. Distinguish the assistant that interprets source material from the application that holds the tasks, and explain OKF as context and MCP as an optional action bridge. Follow `AGENTS.md` for the canonical Help files and their in-app synchronization.

Master copy: the maintainer's private DalbyWeb repository. Edits made in OKF-Todo are welcome and are pulled back into the master before the next update.
