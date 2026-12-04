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
- **Commands Søren runs:** give each in its own code block, starting with `cd C:\git\OKF-Todo;`, with no `PS …>` prompt and no output lines. PowerShell runs every pasted line as a command: on the 1.0.4 release, pasted terminal output ran an old `-Draft` command again (the dirty-tree check stopped it). When he reports an error, read his terminal before answering.

## 0. Find the version and where it stands

1. **Find the version.** Read `server.json` (`version`) and the newest file in `docs/release-notes/` (`vX.Y.Z.md`). They must agree. The Store version is the same with `.0` added (`1.0.4.0`).
2. **Check each place.** Fill in this table and show it to Søren before doing anything:

| Place | How to check |
|---|---|
| GitHub release | `gh release view vX.Y.Z -R dalby-md/OKF-Todo` |
| Microsoft Store | The Store catalog (below). The public Store page shows no version number |
| dalby.md release notes and feed | `C:\git\DalbyWeb\content\releases\okf-todo.json`, then https://dalby.md/projects/okf-todo/releases once deployed |
| MCP Registry | https://registry.modelcontextprotocol.io/v0.1/servers?search=io.github.dalby-md/okf-todo |
| Glama | https://glama.ai/mcp/servers/dalby-md/OKF-Todo, or Glama's "Release … published" mail |
| Listings | `docs/listings.md`, only if the pitch, features or platforms changed |

The Store catalog gives the live package version, its "What's new" text and when it last changed:

```powershell
$p = (Invoke-RestMethod "https://displaycatalog.mp.microsoft.com/v7.0/products/9PP5FM2933BR?market=DK&languages=en-us").Product; $p.LastModifiedDate; $p.DisplaySkuAvailabilities[0].Sku.Properties.Packages.PackageFullName; $p.DisplaySkuAvailabilities[0].Sku.LocalizedProperties[0].ReleaseNotes
```

The package name contains the version (`SrenDalby.OKF-Todo_1.0.4.0_x64__…`). Partner Center's "submission processed" mail does not say what the submission contained, so check the catalog before deciding that the Store is done.

Then work through the places that are not done yet, in this order.

## 1. GitHub release

- **Tag and title:** the tag is `vX.Y.Z` and the title is "OKF Todo X.Y.Z". The body is `docs/release-notes/vX.Y.Z.md`.
- **Installer asset:** the release must include the installer with the fixed name `Okf-Todo-win-x64-setup.exe`. Releases are immutable, so an asset can't be added later. Before Søren publishes, check that the file is ready, built as described in `docs/installer-build-and-signing.md`.
- **Signing:** the installer is signed with Søren's Certum certificate through SimplySign Desktop, which only he can connect. Give him the commands from "Build a signed installer" in `docs/installer-build-and-signing.md` with the version filled in, including the signature check.
- **Unsigned is Søren's choice:** when SimplySign is not available he may release unsigned. Build with `build-installer.ps1 -Version X.Y.Z` alone, and make sure the release notes say the installer is not code-signed and how to get past SmartScreen (More info, then Run anyway). If the build cannot find Inno Setup, set `$env:ISCC_PATH = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"` first.
- **Coordinated with the Store:** follow "Coordinate a Store and GitHub release" in that guide. Check the Store catalog first: what Søren runs depends on it.
  - **Store still in certification:** two separate commands. The first only creates a **draft**, which only Søren can see; nothing is public yet:

    ```powershell
    cd C:\git\OKF-Todo; .\installer\publish-github-release.ps1 -Version X.Y.Z -Tag vX.Y.Z -Title 'OKF Todo X.Y.Z' -NotesFile docs\release-notes\vX.Y.Z.md -Draft
    ```

    After Partner Center certifies the submission, the second publishes the draft and marks it Latest:

    ```powershell
    cd C:\git\OKF-Todo; .\installer\publish-github-release.ps1 -Tag vX.Y.Z -PublishDraft -Latest
    ```

  - **Store already live:** no reason to wait. Søren creates the draft and publishes it straight after, with the same two commands.
  - **What "Created GitHub release" means:** after `-Draft` the script prints an `untagged-…` address and "Created GitHub release vX.Y.Z". That is the draft, not a published release. A draft has no tag, `gh release view` shows `isDraft: true`, and GitHub's Latest is still the old version. When Søren says it is published, check before going on.
  - **Dirty tree:** creating the release refuses a working tree with uncommitted changes, so everything must be committed first, including skill and listing changes. `-PublishDraft` does not check the tree.
  - **Build commit:** the release commit may be newer than the commit the installer was built from, for example after committing this skill. Compare them with `git diff --stat <build> <release>`; only non-app files may differ.
- **Søren publishes it.** Afterwards, check:
  - `gh release view vX.Y.Z -R dalby-md/OKF-Todo` lists the asset;
  - the release is marked **Latest**;
  - `https://github.com/dalby-md/OKF-Todo/releases/latest/download/Okf-Todo-win-x64-setup.exe` serves this version's installer: download it and compare its SHA-256 with the built installer and the published `.sha256` file.
- **Installer link:** never combine `releases/latest/download` with a versioned file name.

## 2. Microsoft Store

- **The runbook covers this:** follow `packaging/msix/RELEASE-RUNBOOK.md`, sections 3 to 6. Before submitting, refresh the Store screenshot `docs/images/okf-todo-task-workspace.png` with `docs/images/screenshots/capture.ps1` (AGENTS.md).
- **Søren submits** in Partner Center. Certification can take days. The "submission processed" mail reaches Gmail, often forwarded from his Outlook address, and the weekly promotion inbox check reports it.
- **After publication:** check the Store catalog (step 0) for the new package version and "What's new"; the public Store page shows no version number. Record the result in the Microsoft Store row of `docs/listings.md`. Søren may know the Store release is out before any mail arrives; the catalog is the proof.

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
- **Deploying:** Søren commits, pushes and deploys; deployment is manual. dalby.md refuses non-browser clients, so check in the browser, fetching with the cache bypassed:
  1. **First `/release`:** it shows when the live site was built and from which commit. If the build is older than the change, the deploy has not reached the server: the site reads `content/releases/*.json` only when it starts. Tell Søren and wait for a new deploy before checking anything else. (On the 1.0.4 release, the first deploy left the morning build live.)
  2. **Then the content:** `/projects/okf-todo/releases` lists the version first, `/briefs/feed.xml` has an "OKF Todo X.Y.Z" item, and the project page's structured data has `softwareVersion` X.Y.Z.

## 4. MCP Registry

- **The version:** `server.json` must have the released version. That was done in the release commit, if step 0 agreed.
- **Søren publishes.** `mcp-publisher` is not on the PATH, so give the full path (`docs/claude-setup.md`), and it must run in the repository root, where `server.json` is, or it reports "server.json not found":

  ```powershell
  cd C:\git\OKF-Todo; & "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" validate
  ```

  ```powershell
  cd C:\git\OKF-Todo; & "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" publish
  ```

- **Expired sign-in:** `publish` fails with 401 "Invalid or expired Registry JWT token" when the sign-in has expired, as it had by 1.0.4. Søren signs in again, then runs `publish` again:

  ```powershell
  cd C:\git\OKF-Todo; & "$env:LOCALAPPDATA\Programs\mcp-publisher\mcp-publisher.exe" login github
  ```

  It prints a code for https://github.com/login/device. The authorization page names "MCP Registry Login (Prod)". Its **Authorize** button stays grey for a few seconds and until the page has focus: click the page, wait and scroll, or reload and enter the code again. "Successfully logged in" means only signed in; `publish` has not run yet.

- **Check** that the registry shows the new version as latest with status active. The versions list is the clearest: https://registry.modelcontextprotocol.io/v0.1/servers/io.github.dalby-md%2Fokf-todo/versions. The registry is in preview and may reset its data, so if the entry is missing, publish again.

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

## Afterwards: gap review

When the run is done, follow the `skill-gap-review` skill: compare what happened with this skill, and propose changes only for real friction. The skill-gap-review skill is copied here from DalbyWeb.
