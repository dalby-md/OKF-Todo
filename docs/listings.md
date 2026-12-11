# Where OKF Todo is listed

This is the current inventory of every public place that describes OKF Todo,
and how to keep each one accurate. Update it in the same change whenever a
listing is added, changed, or removed. Dated history and outcomes are kept
separately in the promotion plan's Log.

Last checked: 11 December 2026.

## The message

Use the same words everywhere unless a site's length limit forces a shorter
form.

- **Headline:** Turn emails, notes and spreadsheets into tasks with your own AI assistant.
- **Pitch:** OKF Todo is a free, open-source desktop task manager whose included
  MCP server lets Claude Code, Codex and other compatible assistants propose
  tasks and checklists that you approve before anything is saved.
- **Short (60 characters):** Turn emails and notes into tasks with your own AI assistant
- **Short (100 characters):** Local desktop task manager. AI assistants propose
  tasks you approve before anything is saved.

## Official pages

DalbyWeb is the maintainer's private repository behind dalby.md. The
DalbyWeb paths on this page exist only there.

| Where | Link | Shows | Update when | How |
| --- | --- | --- | --- | --- |
| Project page | [dalby.md/projects/okf-todo](https://dalby.md/projects/okf-todo) | Headline, pitch, install links, screenshot, structured data | The pitch, install links, or platforms change | DalbyWeb: `Services/PortfolioContentService.cs`, `Views/Projects/OkfTodo.cshtml`, `Models/SeoMetadata.cs` |
| Release notes | [dalby.md/projects/okf-todo/releases](https://dalby.md/projects/okf-todo/releases) | Every release, newest first | Every release | DalbyWeb: add the release to `content/releases/okf-todo.json` |
| Screenshot tour | [dalby.md/projects/okf-todo/screenshots](https://dalby.md/projects/okf-todo/screenshots) | Seven product screenshots | The interface changes noticeably | DalbyWeb: `Models/OkfTodoScreenshot.cs` and its images |
| GitHub repository | [github.com/dalby-md/OKF-Todo](https://github.com/dalby-md/OKF-Todo) | README: headline, install links, MCP listings. About box: description and topics. Social preview: `docs/images/okf-todo-social-preview.png` (1280×640). CONTRIBUTING.md | The pitch or setup changes | `README.md` in this repository |
| GitHub Discussions | [Project direction, #12](https://github.com/dalby-md/OKF-Todo/discussions/12) | Pinned question: stay local-only, or add optional multi-user and server features? Linked from the README and the project page. | The project direction changes | Edit or unpin it on GitHub, and update the README's "Project direction" section and DalbyWeb's `Views/Projects/OkfTodo.cshtml` with it. |
| GitHub releases | [Releases](https://github.com/dalby-md/OKF-Todo/releases) | Installers and release notes | Every release | [Windows installer guide](installer-build-and-signing.md) |
| Microsoft Store | [9PP5FM2933BR](https://apps.microsoft.com/detail/9PP5FM2933BR) | Store listing and package; winget installs through it (`winget install okf-todo`) | Every Store release | [Store release runbook](../packaging/msix/RELEASE-RUNBOOK.md); agreed values in [Store listing values](../packaging/msix/STORE.md#store-listing-values). Submission 9 (metadata only, package 1.0.2.0 unchanged) passed certification and was published on 29 November 2026. It sets the description opening, short description and short title to the pitch, and corrects the copyright and license fields. Submission 10 (version 1.0.3.0, new screenshots and "What's new") passed certification and was published on 29 November 2026. Verified on 2 December 2026: the Store page shows the new short description, and `winget show --id 9PP5FM2933BR` shows the corrected copyright and MIT license. On 4 December 2026 the Store catalog lists package 1.0.4.0 with the 1.0.4 "What's new"; the public Store page shows no version number. On 5 December 2026 the catalog still lists 1.0.4.0, which closes at start; version 1.0.5.0 fixes that. Submission 13 (1.0.5.0, "What's new": "Startup bug fixed.") went to certification on 5 December 2026, set to publish as soon as it passes. On 11 December 2026 `winget show` gave the version as "Unknown", so whether 1.0.5.0 is live is not yet confirmed. On 5 December 2026 the Store catalog gives the title and short title as "OKF Todo". |

## MCP directories

| Where | Link | Shows | Update when | How |
| --- | --- | --- | --- | --- |
| Official MCP Registry | [io.github.dalby-md/okf-todo](https://registry.modelcontextprotocol.io/v0.1/servers?search=io.github.dalby-md/okf-todo) | 100-character description, website, repository, version 1.0.5 (published 5 December 2026). No package; links to the project page. | Every release | Bump `version` in `server.json`, then `mcp-publisher publish`. See step 7 of the [Store release runbook](../packaging/msix/RELEASE-RUNBOOK.md). The registry is in preview and may reset its data. |
| Glama | [glama.ai/mcp/servers/dalby-md/OKF-Todo](https://glama.ai/mcp/servers/dalby-md/OKF-Todo) | Description, OKF Todo icon, categories, quality scores, release 1.0.6 (Latest, published 5 December 2026, built from commit `6f71313`, the OKF Todo 1.0.5 code; the server reports 1.0.5.0). Glama's release "1.0.5" holds the 1.0.3 code: auto-release published a test of the then-pinned commit under the new GitHub tag, and Glama cannot delete or rename releases | Every release (check its build), and when the description changes | Claimed by dalby-md. Edit under Admin → Listing. The build is configured under Admin → Dockerfile: it installs .NET 8 on Debian, publishes the app and starts it with `--mcp --database-path /data/okf-todo.db`. Leave "Pinned commit SHA" empty so builds use the latest commit: until 5 December 2026 it was pinned to the 1.0.3 commit `4d3d7eb`, so 1.0.4 was never built. Admin → Repository → Sync Server refreshes Glama's copy of the repository. Auto-release (Admin → Releases) is on. |
| awesome-mcp-servers | [Pull request #21100](https://github.com/punkpeye/awesome-mcp-servers/pull/21100) | One line under Workplace & Productivity, with the Glama badge | The pitch changes | Pull request from the `dalby-md/awesome-mcp-servers` fork. The list requires the Glama backlink in this repository's README. |
| awesome-claude-code | [Recommendation issue #3818](https://github.com/hesreallyhim/awesome-claude-code/issues/3818) | Not listed yet. Recommended with a short description of the MCP server and its approval workflow | The pitch or MCP tools change | Recommended by Søren on 2 December 2026 through the list's issue form. The list accepts only recommendations made by people, one at a time; an automated check validates the form and a maintainer decides. The check passed on 2 December 2026. A typo in the display name ("OKF Todox") was corrected in the issue on 3 December 2026. |
| mcp.so | [Submission issue #8363](https://github.com/chatmcp/mcpso/issues/8363) | Name, pitch, tools, install steps, platform, license | The pitch or install steps change | Free submissions are GitHub issues in `chatmcp/mcpso`, reviewed by its maintainers. The site's $39 paid listing is not used. Submitted on 29 November 2026. On 11 December 2026 it was not listed, and the issue was still open with no labels or comments. |
| mcpservers.org | [mcpservers.org/servers/dalby-md/okf-todo](https://mcpservers.org/servers/dalby-md/okf-todo) | Productivity category, the pitch, GitHub link and star count, and the README as the description. Found live on 4 December 2026 | The pitch changes | Submitted on 2 December 2026 through the free plan of [the submit form](https://mcpservers.org/submit), with contact@dalby.md as contact. It went live without an approval mail to Gmail. Changes go through the listing's **Request update** link. The $39 Premium option was not used. |
| Serverdex | [serverdex.io/server/io-github-dalby-md-okf-todo](https://serverdex.io/server/io-github-dalby-md-okf-todo) | The MCP Registry entry (name, 100-character description, version, Productivity category), repository facts from GitHub, a README excerpt, and a report card (grade A, 80/100 on 11 December 2026) | Nothing to do by hand; it reads the official MCP Registry and GitHub | Serverdex listed OKF Todo from the official MCP Registry. Søren claimed it on 8 December 2026, and the page says "Claimed by the publisher". The claim stays live only while dalby.md links to Serverdex: the badge in the dalby.md site footer (DalbyWeb commit `6a93dd5`, 9 December 2026) is that link. The footer link leaves out the `utm_source` parameter from Serverdex's suggested badge code. |
| AI-Powered | [ai-powered.com/mcp/okf-todo](https://ai-powered.com/mcp/okf-todo) | The 100-character short form as subtitle, a description written from the README, the project page and the MCP Registry entry, features, use cases, an FAQ, version 1.0.5, MIT, links to dalby.md and the repository, and similar servers (ToDowl, Taskaid, Vector ToDo, Todour) | Nothing to do by hand; it reads the official MCP Registry | Found on 11 December 2026: Google Search Console listed the Taskaid page on the same site as a referring page for the project page. The listing said "Listing updated 12 days ago". Its Platforms field says Windows, macOS and Linux, and its intro adds CLI and Self-hosted, although macOS and Linux are source builds only; its own About text correctly calls OKF Todo a Windows app. On 11 December 2026 Søren e-mailed info@ai-powered.com, the address its listing policy gives for makers' corrections, asking to change Platforms to Windows and remove macOS, Linux and Self-hosted. The mail bounced because the mailbox does not exist, so no correction has reached AI-Powered. Its "Add a README badge" offer was not used. |
| mcp.directory | [mcp.directory](https://mcp.directory/servers?q=okf) | Not listed yet. It reads the name, license, tools and README from GitHub; the short description is the 100-character short form | The pitch or README changes | Submitted on 2 December 2026 through [the submit form](https://mcp.directory/submit), with contact@dalby.md for the notification. It says it publishes within 24 hours; on 11 December 2026 a search for "okf" still found nothing, and no mail from mcp.directory had arrived in Gmail. Once listed, it can be claimed for edit access by emailing hello@mcp.directory. |
| MCP Market | [mcpmarket.com](https://mcpmarket.com) | Not listed | — | Not submitted. On 2 December 2026 its submit form offered only the paid $29 "Get Listed Now" option, with no free review. Check again if a free option returns; it may also add servers by itself. |
| PulseMCP | [pulsemcp.com](https://www.pulsemcp.com/servers) | Not listed yet | — | Submissions paused since 3 September 2026. PulseMCP says it imports servers from the official MCP Registry automatically once it reopens, so no separate submission is needed. |
| Smithery | [smithery.ai](https://smithery.ai) | Not applicable | — | Since 31 October 2026 Smithery is a curated directory of verified, mostly remote servers run by Arcade.dev, with no submissions or accounts. A local server like OKF Todo does not fit. |

The README's "Connect an MCP client" section links to the MCP Registry and
Glama. Keep that Glama badge: awesome-mcp-servers checks for it.

## Software directories

| Where | Link | Shows | Update when | How |
| --- | --- | --- | --- | --- |
| AlternativeTo | [alternativeto.net/software/okf-todo](https://alternativeto.net/software/okf-todo/about/) | Short description (the pitch), full description, features, alternatives, screenshots | The pitch or features change | Contribute → Edit / Update Information, signed in to Søren's AlternativeTo account. Edits wait for moderation. The pitch has been live since 2 December 2026. An edit removing the retired video was submitted on 2 December 2026 and approved the same day; on 3 December 2026 the listing showed no video. The video itself is unlisted on YouTube. |
| Dansk Tech Stack | [dansktechstack.dk](https://dansktechstack.dk/) | Name, project-page link, Danish description and alternatives (Todoist, Microsoft To Do). Not shown on the English version of the site. | The pitch or alternatives change | Listed since 15 October 2026 through [pull request #154](https://github.com/Boligforeningsweb/dansk-tech/pull/154). Update by pull request to `products.json` in `Boligforeningsweb/dansk-tech`; the description must be one or two sentences in Danish. This repository's `products.json` is a copy of the live entry. |
| LibHunt | [libhunt.com/r/OKF-Todo](https://www.libhunt.com/r/OKF-Todo) | Repository stats, license, primary language, posts that mention it, and similar projects | Nothing to do by hand | LibHunt added the repository by itself from the DEV posts; found on 2 December 2026, so no submission was needed. It reads the language from GitHub and picks similar projects from that. Until 2 December 2026 GitHub counted OKF Todo as JavaScript because of the bundled editor libraries; since `.gitattributes` marks them as vendored, it counts C# first, so LibHunt should follow on its next refresh. |
| DevHunt | [devhunt.org/tool/okf-todo](https://devhunt.org/tool/okf-todo) | Logo, slogan (60-character short form), description (pitch plus local data, validation, platforms and license), three screenshots, Open Source and MCP categories, and Søren's first comment | The pitch or screenshots change | Submitted on 2 December 2026, signed in to Søren's DevHunt account; edit it under the account's tools. Free launch, scheduled by DevHunt for 25 November 2031, with a nofollow link; the paid options ($19–$49 and up) were not used. AI answers to comments are switched off. |
| Toolfinder | [toolfinder.com/tools/okf-todo](https://toolfinder.com/tools/okf-todo) (live since 4 December 2026 at the latest; it does not say free or open source, and Søren chose not to pay for editing) | Logo, name, 31-character summary ("Local tasks your AI can propose"), categories To Do List Apps and AI Tools, Windows, link to the project page | Only with a paid upgrade: the $19 Tool Listing cannot be edited after it is listed; editing needs Vendor Pro ($79 a year) | Submitted and paid ($19 one time) by Søren on 2 December 2026, with contact@dalby.md for the receipt and go-live email. Toolfinder reviews by hand and lists within 72 hours, or refunds. Questions: tools@keepproductive.com. |
| OpenAlternative | [openalternative.co](https://openalternative.co) (listing address not known yet) | Not listed yet | The pitch changes | Submitted by Søren on 2 December 2026, signed in to OpenAlternative with his Google account. Waiting for review; on 11 December 2026 the site's search found nothing for "okf". Record the listing address here once it is approved. |
| Product Hunt | [producthunt.com/products/okf-todo](https://www.producthunt.com/products/okf-todo) | Tagline (60-character short form) and description (pitch plus "Your data stays on your computer.") | The pitch changes; post updates for new videos or packages | Edit Product on the product page. |
| SaaSHub | [saashub.com/okf-todo](https://www.saashub.com/okf-todo) (once listed) | Name, project-page link, short description (60-character short form), description (the pitch plus "Your data stays on your computer."), free and open source, Windows, alternatives Todoist, Microsoft To Do and TickTick | The pitch or alternatives change | Submitted by Søren on 2 December 2026 through [the submit form](https://www.saashub.com/services/submit), signed in to his SaaSHub account. SaaSHub does not accept submissions made by AI agents, so Søren submits and edits it himself. Naming competitors keeps the entry out of the bottom of the queue; verifying the product moves it up. On 11 December 2026 the expected page returned 404 and a search for "OKF Todo" did not find it. |
| tools.cafe | [tools.cafe/p/okf-todo](https://tools.cafe/p/okf-todo) (404 until it goes live) | Not in the directory yet. Name, project-page link, tagline (60-character short form), tools.cafe's own screenshot of the task workspace, the app icon as logo, description (the pitch plus local data, Windows and MIT), three features, Productivity category | The pitch changes | tools.cafe reserved a page for OKF Todo and sent a claim link. Claimed on 11 December 2026 on the free plan, signed in as contact@dalby.md; the paid Featured and Growth plans ($19 and $29) were not used. The dashboard shows it queued for 10 January 2027 with a nofollow link. It is published, with a dofollow link, only once tools.cafe finds its badge on dalby.md and the badge stays there. On 11 December 2026 the badge was added to the dalby.md footer beside the Serverdex badge (DalbyWeb `Views/Shared/_Layout.cshtml`). It links to https://tools.cafe, and its image is a local copy, so visitors make no request to tools.cafe. After the deploy on 11 December 2026, Verify in the dashboard reported "Badge found", and the backlink changed from nofollow to dofollow; the local image copy is enough. The same day Søren had the badge removed from the footer again. tools.cafe requires the badge to stay, so expect it to drop the queue spot or the dofollow link once it next checks. Manage it from the dashboard at tools.cafe/dashboard. |
| BundleDex | [bundledex.net/bundles/okf-todo](https://bundledex.net/bundles/okf-todo) | Name "OKF-Todo", the GitHub About description and topics, stars, MIT, OKF version and conformance | The GitHub About description or topics change | Nothing to do by hand. BundleDex found the repository by itself: its daily scan of public GitHub repositories copies the About description and topics. On 3 December 2026 it listed the bundle as OKF 0.1, conformant. On 5 December 2026 it still showed OKF 0.1 although the bundle has declared 0.3 since 3 December, so Søren asked contact@bundledex.com, from contact@dalby.md, to read the repository again. On 11 December 2026 the page's heading showed "OKF ✓ v0.3", but its Bundle info table still said "OKF Version: unversioned", "Conformant: Yes" and "Updated: December 3, 2026". No reply from BundleDex had arrived in Gmail. The free form at bundledex.net/submit, which needs no account, is not needed. |
| awesome-okf | [Pull request #13](https://github.com/linyiru/awesome-okf/pull/13) | One line under Community Tools, plus the generated concept file `bundle/community-tools/okf-todo.md` | The pitch changes, or OKF Todo stops shipping its OKF bundle | Pull request from the `dalby-md/awesome-okf` fork, opened on 3 December 2026. The list's contribution guide requires running `node scripts/build-okf-bundle.mjs` and committing the regenerated `bundle/`. Its maintainer had merged nothing since 31 July 2026, and four similar pull requests were still open. |

## Articles and posts

| Where | Link | Notes |
| --- | --- | --- |
| DEV: introduction | [OKF Todo: a free, open-source task manager with OKF and MCP](https://dev.to/dalby/okf-todo-a-free-open-source-task-manager-with-okf-and-mcp-a4n) | Corrected to MIT on 13 November 2026 and updated to the current pitch on 2 December 2026. Links the demonstration kit (`demonstratio-kit/README.md`), so keep that path. The walkthrough article "Picking up a failed deployment the next morning" was deleted from DEV on 2 December 2026. |
| DEV: brief | [Safe AI write access to a local app depends on the application, not the prompt](https://dev.to/dalby/safe-ai-write-access-to-a-local-app-depends-on-the-application-not-the-prompt-21if) | Republished on 2 December 2026 from the dalby.md Technical Brief, with its canonical URL pointing to dalby.md. Update both together. The DEV account handle changed from `soeredalby` to `dalby` on 2 December 2026; old article addresses redirect. |
| LinkedIn | [Introduction post](https://www.linkedin.com/posts/sdalby_codex-activity-7493181791499907072-Xhwk) | On hold |
| Reddit | [r/localfirst](https://www.reddit.com/r/localfirst/comments/1vmm0ln/offline_todo_app_designed_to_work_directly_with/) · [r/ShowYourProduct](https://www.reddit.com/r/ShowYourProduct/comments/1wslb45/free_and_open_source_a_local_todo_manager/) · [r/opensourcealternative, 3 Oct](https://www.reddit.com/r/opensourcealternative/comments/1wwwasv/free_and_open_source_a_local_todo_manager/) · [r/opensourcealternative, 8 Oct](https://www.reddit.com/r/opensourcealternative/comments/1x0l3mu/free_and_open_source_a_local_todo_manager/) · [r/foss](https://www.reddit.com/r/foss/comments/1x0wkvs/free_and_open_source_a_local_todo_manager/) · [r/mcp, 2 Dec](https://www.reddit.com/r/mcp/comments/1ybbkll/okf_todo_a_free_opensource_local_task_manager/) · [r/ClaudeAI, 2 Dec](https://www.reddit.com/r/ClaudeAI/comments/1ybck2q/six_months_building_a_desktop_app_with_claude/) | No new Reddit posts or crossposts. The existing posts stay up; reply only to new comments on them. The r/mcp post (2 December 2026) is about the MCP server's design and links the safe-write brief. The r/ClaudeAI post (2 December 2026) is about building OKF Todo with Claude Code and Codex. |
| Photino.NET Discussions | [Reply in "Where and how are you using Photino?"](https://github.com/tryphotino/photino.NET/discussions/172#discussioncomment-20091573) | Posted on 2 December 2026 as dalby-md. Describes the Photino setup, packaging and the blank-window startup fix; links the repository. Update if the architecture changes. |
| OKF Discussions | [OKF Todo: a desktop app that installs an OKF v0.3 bundle describing its own database](https://github.com/open-knowledge-format/open-knowledge-format/discussions/33) | Posted in Show and tell on 4 December 2026 as dalby-md. Describes the installed OKF v0.3 bundle, how the Help hands an assistant the paths, and how the bundle is generated and validated. Update if the bundle's file count, OKF version or generator changes. |
| YouTube | [Excel-to-tasks video](https://youtu.be/cXIRZgOagrA) | Retired on 22 November 2026; unlist or remove it |

## Feeds

| Feed | Link | Carries |
| --- | --- | --- |
| dalby.md | [dalby.md/briefs/feed.xml](https://dalby.md/briefs/feed.xml) | Technical Briefs and OKF Todo releases |
| GitHub releases | [releases.atom](https://github.com/dalby-md/OKF-Todo/releases.atom) | Every GitHub release |

Both work in a feed reader without an account.

## On each release

The `release-follow-up` skill holds the procedure, with how to check each
place. These are the places it covers:

1. Publish the GitHub release with the fixed-name installer, marked Latest.
2. Submit the Store release with its "What's new" text and the screenshot
   `docs/images/okf-todo-task-workspace.png`, refreshed for this release with
   `docs/images/screenshots/capture.ps1`.
3. Add the release to `content/releases/okf-todo.json` in the private
   DalbyWeb repository, so the release notes page and the dalby.md feed
   include it.
4. Bump `version` in `server.json` and publish it to the MCP Registry.
5. Check that Glama built and released the new version. If not, first check
   that "Pinned commit SHA" under Admin → Dockerfile is empty, then sync under
   Admin → Repository, and start Build & Release on Admin → Dockerfile if the
   sync didn't start a build of the release commit.
6. If the pitch, features, or platforms changed, update the project page, the
   repository README, and the directory listings above.
7. If the OKF bundle under `docs/okf/todo-database` changed since the previous
   release, check that BundleDex, the awesome-okf pull request and the OKF
   Discussions post still describe it, above all its OKF version.
8. Record what you checked: update the rows and "Last checked" in this file,
   and add dated entries to the promotion plan's Log.
