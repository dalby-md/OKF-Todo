---
name: release-follow-up
description: After an OKF Todo version is built, take it through every public place that must show it - GitHub release, Microsoft Store, dalby.md release notes and feed, MCP Registry, Glama and the directory listings - checking each one, leaving the publishing steps to Søren, and recording what is done and what is still open. Use when Søren says a release is out or ready, asks what is left for a release, or asks to follow up on a version.
---

# Release follow-up

Building and packaging a release is covered by the `photino-packaging` skill and `packaging/msix/RELEASE-RUNBOOK.md`. This skill starts when the version is ready to go out, and ends when every public place shows it, or says why not yet.

Sources:
- the "On each release" list in `docs/listings.md`;
- the Store runbook `packaging/msix/RELEASE-RUNBOOK.md`;
- DalbyWeb's AGENTS.md rule on the installer link (`C:\git\DalbyWeb\AGENTS.md`).

## Rules

- **Søren publishes.** He creates the GitHub release, submits in Partner Center, runs `mcp-publisher publish` (it signs in with his GitHub account) and commits and pushes. Prepare each step, give him the exact command or values, and check the result afterwards.
- **Never commit or push**, in OKF-Todo or DalbyWeb.
- **Check, don't assume.** A version in `server.json` or a file in `docs/release-notes/` is not proof that anything is published. Check every public place.
- **No tracking parameters** in any link.
- **Release notes in house style:** write them with the `proofread` skill.

## 0. Find the version and where it stands

1. **Find the version.** Read `server.json` (`version`) and the newest file in `docs/release-notes/` (`vX.Y.Z.md`). They must agree. The Store version is the same with `.0` added (`1.0.4.0`).
2. **Check each place.** Fill in this table and show it to Søren before doing anything:

| Place | How to check |
|---|---|
| GitHub release | `gh release view vX.Y.Z -R dalby-md/OKF-Todo` |
| Microsoft Store | Partner Center (Søren) or the public Store page https://apps.microsoft.com/detail/9PP5FM2933BR |
| dalby.md release notes and feed | `C:\git\DalbyWeb\content\releases\okf-todo.json`, then https://dalby.md/projects/okf-todo/releases once deployed |
| MCP Registry | https://registry.modelcontextprotocol.io/v0.1/servers?search=io.github.dalby-md/okf-todo |
| Glama | https://glama.ai/mcp/servers/dalby-md/OKF-Todo, or Glama's "Release … published" mail |
| Listings | `docs/listings.md`, only if the pitch, features or platforms changed |

Then work through the places that are not done yet, in this order.

## 1. GitHub release

- **Tag and title:** the tag is `vX.Y.Z` and the title is "OKF Todo X.Y.Z". The body is `docs/release-notes/vX.Y.Z.md`.
- **Installer asset:** the release must include the installer with the fixed name `Okf-Todo-win-x64-setup.exe`. Releases are immutable, so an asset can't be added later. Before Søren publishes, check that the file is ready, built as described in `docs/installer-build-and-signing.md`.
- **Signing:** the installer is signed with Søren's Certum certificate through SimplySign Desktop, which only he can connect. Give him the commands from "Build a signed installer" in `docs/installer-build-and-signing.md` with the version filled in, including the signature check.
- **Coordinated with the Store:** follow "Coordinate a Store and GitHub release" in that guide.
  - While the Store submission is in certification, Søren creates a **draft** with `installer\publish-github-release.ps1 ... -Draft`.
  - After Partner Center certifies the submission, he publishes the draft with `-PublishDraft -Latest`.
  - The publisher refuses a dirty working tree, so everything must be committed first, including skill and listing changes.
- **Søren publishes it.** Afterwards, check:
  - `gh release view vX.Y.Z -R dalby-md/OKF-Todo` lists the asset;
  - the release is marked **Latest**;
  - `https://github.com/dalby-md/OKF-Todo/releases/latest/download/Okf-Todo-win-x64-setup.exe` resolves to this version's asset.
- **Installer link:** never combine `releases/latest/download` with a versioned file name.

## 2. Microsoft Store

- **The runbook covers this:** follow `packaging/msix/RELEASE-RUNBOOK.md`, sections 3 to 6. Before submitting, refresh the Store screenshot `docs/images/okf-todo-task-workspace.png` with `docs/images/screenshots/capture.ps1` (AGENTS.md).
- **Søren submits** in Partner Center. Certification can take days. The "submission processed" mail reaches Gmail, often forwarded from his Outlook address, and the weekly promotion inbox check reports it.
- **After publication:** check that the public Store page shows the new version and "What's new", as runbook section 6 describes. Record the result in the Microsoft Store row of `docs/listings.md`.

## 3. dalby.md release notes and feed

- **The entry:** in DalbyWeb, add the release at the top of `content/releases/okf-todo.json`, newest first:

  ```json
  {
    "version": "X.Y.Z",
    "published": "YYYY-MM-DD",
    "url": "https://github.com/dalby-md/OKF-Todo/releases/tag/vX.Y.Z",
    "summary": "<one sentence from the release notes>"
  }
  ```

  The date is the GitHub release date. Add the entry only once the GitHub release exists, because the site validates that the URL is absolute https.
- **What follows from it:** the release notes page, the feed `/briefs/feed.xml` and the structured data's `softwareVersion` all come from this file. Nothing else in DalbyWeb needs changing for a release.
- **Deploying:** Søren commits, pushes and deploys; deployment is manual. Afterwards, check that `/projects/okf-todo/releases` lists the version, and that `/release` shows the new build. dalby.md refuses non-browser clients, so use the browser.

## 4. MCP Registry

- **The version:** `server.json` must have the released version. That was done in the release commit, if step 0 agreed.
- **Søren publishes,** from the repository root:

  ```powershell
  & "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" validate
  & "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" publish
  ```

  `mcp-publisher` is not on the PATH, so give the full path (`docs/claude-setup.md`).

- **Check** that the registry address in the table above shows the new version and status active. The registry is in preview and may reset its data, so if the entry is missing, publish again.

## 5. Glama

Glama builds from GitHub by itself and mails "Build succeeded" and "Release X.Y.Z published". If neither mail arrives within a day of the GitHub release, check the Glama page. If it still shows the old version, ask Søren to start a build under Admin → Dockerfile.

## 6. Listings

Only if this release changed the pitch, features, platforms or install links:
- check every row in `docs/listings.md`;
- update the listings that show the changed text, using the `directory-submission` skill's rules (DalbyWeb);
- update the project page in DalbyWeb if needed.

Otherwise do nothing here.

## 7. Record it

- **listings.md:** update "Last checked" in `docs/listings.md` and the rows you checked.
- **Log tab:** add a dated paragraph to the relevant rows of the promotion doc's Log tab (https://claude.ai/artifact/XpaP8fRdsdZYGhDtCLXNCY, node `f519be77-8f4e`, full ids). The Microsoft Store, MCP Registry and Glama rows get one each.
- **Report to Søren:** the table from step 0 with each place done, waiting (for whom or what) or not needed, and the files changed in each repository.
