---
name: release-follow-up
description: After an OKF Todo version is built, take it through every public place that must show it - GitHub release, Microsoft Store, dalby.md release notes and feed, MCP Registry, Glama, the directory listings and, when the OKF bundle changed, BundleDex, awesome-okf and the OKF discussion - checking each one, leaving the publishing steps to Søren, and recording what is done and what is still open. Use when Søren says a release is out or ready, asks what is left for a release, or asks to follow up on a version.
---

# Release follow-up

Building and packaging a release is covered by the `photino-packaging` skill and `packaging/msix/RELEASE-RUNBOOK.md`. This skill starts when the version is ready to go out, and ends when every public place shows it, or says why not yet.

Sources:
- the "On each release" list in `docs/listings.md`;
- the Store runbook `packaging/msix/RELEASE-RUNBOOK.md`;
- DalbyWeb's AGENTS.md rule on the installer link (`C:\git\DalbyWeb\AGENTS.md`).

## Rules

- **Søren publishes.** He creates the GitHub release, submits in Partner Center, runs `mcp-publisher publish` (it signs in with his GitHub account) and commits and pushes. Prepare each step, give him the exact command or values, and check the result afterwards. The exception is Glama (step 5): you sync and build it yourself in his signed-in Chrome, but ask before changing its settings.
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
| Glama | https://glama.ai/mcp/servers/dalby-md/OKF-Todo/admin/releases in Chrome, or Glama's "Release … published" mail |
| Listings | `docs/listings.md`, only if the pitch, features or platforms changed |
| OKF bundle listings | Only if the OKF bundle changed since the previous release (step 7) |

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

Glama builds a Docker image of the MCP server from GitHub. Auto-release is on (Admin → Releases): when a build test passes, Glama publishes it under the newest GitHub release tag. When that number was already taken, on 5 December 2026, it used the next patch number. Glama can't delete or rename a release, so a wrong one stays in the list. That happened on the 1.0.5 release. Builds were pinned to the 1.0.3 commit, a sync started a test of that commit, and auto-release published it as "1.0.5". The real 1.0.5 code then became Glama's "1.0.6". So check the pin before anything else, and check which commit each release was built from.

**Check:** open https://glama.ai/mcp/servers/dalby-md/OKF-Todo/admin/releases. If X.Y.Z is listed, open its "View build test" and check that the build log says `git checkout <release commit>`. If so, Glama is done; record it in step 8. Otherwise, build it as below once the GitHub release is published.

**Build it yourself** in Claude in Chrome, where Søren is signed in to Glama through GitHub. The built-in browser pane has no Glama session. If Glama shows its sign-in page, ask Søren to sign in there; never sign in for him.

1. **Pinned commit first:** on Admin → Dockerfile (`…/admin/dockerfile`), read the "Pinned commit SHA (optional)" field. The placeholder shows the head commit, so read the input `pinnedCommitSha` with JavaScript to tell a pinned value from the placeholder. An empty value means builds use the latest commit. If a value is pinned, show Søren which commit it is (`git log -1 <sha>`) and clear it only after his yes, because it changes Glama's settings. Don't sync while a commit is pinned: the sync's own test would build the pinned commit, and auto-release would publish it under the new tag. The pin was cleared on 5 December 2026 and should stay empty.
2. **Sync:** on Admin → Repository (`…/admin/repository`), click **Sync Server**. "Last known commit" should change to the commit `git rev-parse --short origin/main` gives in OKF-Todo. Reload the page after 10 to 20 seconds to see it.
3. **The sync's test:** a sync starts a build test by itself. While it runs, the Dockerfile page shows "A test is already in progress" instead of the form. Open it from "Recent Tests" and wait until its status is `success` or `failed`; it takes about a minute. If it passed and built the release commit, auto-release publishes it as X.Y.Z: go to step 5 and don't click Build & Release, which would publish the same code again under the next patch number.
4. **Build & Release, only if no test of the release commit ran:** with the pin empty and "Current head commit" at the release commit, click **Build & Release**. The page moves to the new test.
5. **Check the test:** when its status is `success`, check its build log. It must say `git checkout <release commit>`, and the MCP handshake must report `serverInfo` version `X.Y.Z.0`. If it failed, show Søren the end of the log. Glama's build spec installs .NET 8 on Debian, so a change of target framework in `Okf-Todo.csproj` also needs the build steps changed under Admin → Dockerfile, after his yes.
6. **Check the release:** after about a minute, Admin → Releases lists the new release as Latest. Open its "View build test" and confirm it is the test from step 5. Record the number Glama gave it in `docs/listings.md`, if it isn't X.Y.Z. If the test page still says no release has been created after a few minutes, tell Søren rather than clicking "Create Release".

Close the Chrome tab you opened when you are done.

## 6. Listings

Only if this release changed the pitch, features, platforms or install links:
- check every row in `docs/listings.md`;
- update the listings that show the changed text, using the `directory-submission` skill's rules (DalbyWeb);
- update the project page in DalbyWeb if needed.

Otherwise do nothing here.

## 7. OKF bundle listings

These listings describe OKF Todo's OKF bundle, not the app version, so they matter only when the bundle changed. Find out with `git diff --stat vPREV vX.Y.Z -- docs/okf/todo-database` (`vPREV` is the previous release tag). No output means no change: do nothing here. On the 1.0.4 release the bundle moved to OKF v0.3 and nothing checked these places, so BundleDex still showed v0.1 two days later.

If the bundle changed:
- **BundleDex** (https://bundledex.net/bundles/okf-todo): its "OKF Version" must match `okf_version` in `docs/okf/todo-database/index.md`. It scans GitHub by itself, so give it a day. Its submit form is for bundles it doesn't list yet and says nothing about refreshing one it lists. If it still shows the old version after a day, draft a short note for Søren to send through its contact page (https://bundledex.net/contact: an email address or GitHub issues), asking it to read the repository again. Søren sends it.
- **awesome-okf** (pull request #13 in `linyiru/awesome-okf`, see `docs/listings.md`): check with `gh pr view 13 -R linyiru/awesome-okf`. If it is merged, check that the list's generated concept file `bundle/community-tools/okf-todo.md` still describes the current bundle. If it is still open and the description is out of date, tell Søren what to change in the pull request.
- **OKF Discussions** (https://github.com/open-knowledge-format/open-knowledge-format/discussions/33): if the bundle's OKF version, file count or generator changed, draft the edit to the post with the `community-post` skill (DalbyWeb). Søren posts it.

## 8. Record it

- **listings.md:** update "Last checked" in `docs/listings.md` and the rows you checked.
- **Log tab:** add a dated paragraph to the relevant rows of the promotion doc's Log tab (https://claude.ai/artifact/XpaP8fRdsdZYGhDtCLXNCY, node `f519be77-8f4e`, full ids). The Microsoft Store, MCP Registry and Glama rows get one each.
- **Report to Søren:** the table from step 0 with each place done, waiting (for whom or what) or not needed, and the files changed in each repository.

## Afterwards: gap review

When the run is done, follow the `skill-gap-review` skill: compare what happened with this skill, and propose changes only for real friction. The skill-gap-review skill is copied here from DalbyWeb.
