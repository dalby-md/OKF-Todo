# Where OKF Todo is listed

This is the current inventory of every public place that describes OKF Todo,
and how to keep each one accurate. Update it in the same change whenever a
listing is added, changed, or removed. Dated history and outcomes are kept
separately in the promotion plan's Log.

Last checked: 29 November 2026.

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
| Microsoft Store | [9PP5FM2933BR](https://apps.microsoft.com/detail/9PP5FM2933BR) | Store listing and package; winget installs through it (`winget install okf-todo`) | Every Store release | [Store release runbook](../packaging/msix/RELEASE-RUNBOOK.md); agreed values in [Store listing values](../packaging/msix/STORE.md#store-listing-values). Submission 9 (metadata only, package 1.0.2.0 unchanged) passed certification and was published on 29 November 2026. It sets the description opening, short description and short title to the pitch, and corrects the copyright and license fields. Submission 10 (version 1.0.3.0, new screenshots and "What's new") passed certification and was published on 29 November 2026. The public Store title is still "OKF-Todo": reserve "OKF Todo" under Manage app names and select it in a later submission to change it. |

## MCP directories

| Where | Link | Shows | Update when | How |
| --- | --- | --- | --- | --- |
| Official MCP Registry | [io.github.dalby-md/okf-todo](https://registry.modelcontextprotocol.io/v0.1/servers?search=io.github.dalby-md/okf-todo) | 100-character description, website, repository, version 1.0.3. No package; links to the project page. | Every release | Bump `version` in `server.json`, then `mcp-publisher publish`. See step 7 of the [Store release runbook](../packaging/msix/RELEASE-RUNBOOK.md). The registry is in preview and may reset its data. |
| Glama | [glama.ai/mcp/servers/dalby-md/OKF-Todo](https://glama.ai/mcp/servers/dalby-md/OKF-Todo) | Description, OKF Todo icon, categories, quality scores, release 0.1.1 (built from the OKF Todo 1.0.3 commit; Glama numbers its releases itself) | The description or build changes | Claimed by dalby-md. Edit under Admin → Listing. The build is configured under Admin → Dockerfile: it installs .NET 8 on Debian, publishes the app and starts it with `--mcp --database-path /data/okf-todo.db`. The Admin → Releases page has an auto-release option for new GitHub releases. |
| awesome-mcp-servers | [Pull request #21100](https://github.com/punkpeye/awesome-mcp-servers/pull/21100) | One line under Workplace & Productivity, with the Glama badge | The pitch changes | Pull request from the `dalby-md/awesome-mcp-servers` fork. The list requires the Glama backlink in this repository's README. |
| mcp.so | [Submission issue #8363](https://github.com/chatmcp/mcpso/issues/8363) | Name, pitch, tools, install steps, platform, license | The pitch or install steps change | Free submissions are GitHub issues in `chatmcp/mcpso`, reviewed by its maintainers. The site's $39 paid listing is not used. Submitted on 29 November 2026; not yet listed. |
| PulseMCP | [pulsemcp.com](https://www.pulsemcp.com/servers) | Not listed yet | — | Submissions paused since 3 September 2026. PulseMCP says it imports servers from the official MCP Registry automatically once it reopens, so no separate submission is needed. |
| Smithery | [smithery.ai](https://smithery.ai) | Not applicable | — | Since 31 October 2026 Smithery is a curated directory of verified, mostly remote servers run by Arcade.dev, with no submissions or accounts. A local server like OKF Todo does not fit. |

The README's "Connect an MCP client" section links to the MCP Registry and
Glama. Keep that Glama badge: awesome-mcp-servers checks for it.

## Software directories

| Where | Link | Shows | Update when | How |
| --- | --- | --- | --- | --- |
| AlternativeTo | [alternativeto.net/software/okf-todo](https://alternativeto.net/software/okf-todo/about/) | Short description (the pitch), full description, features, alternatives, video | The pitch or features change | Contribute → Edit / Update Information. Edits wait for moderation. The pitch was submitted on 28 November 2026. The retired video still needs removing. |
| Dansk Tech Stack | [dansktechstack.dk](https://dansktechstack.dk/) | Name, project-page link, Danish description and alternatives (Todoist, Microsoft To Do). Not shown on the English version of the site. | The pitch or alternatives change | Listed since 15 October 2026 through [pull request #154](https://github.com/Boligforeningsweb/dansk-tech/pull/154). Update by pull request to `products.json` in `Boligforeningsweb/dansk-tech`; the description must be one or two sentences in Danish. This repository's `products.json` is a copy of the live entry. |
| Product Hunt | [producthunt.com/products/okf-todo](https://www.producthunt.com/products/okf-todo) | Tagline (60-character short form) and description (pitch plus "Your data stays on your computer.") | The pitch changes; post updates for new videos or packages | Edit Product on the product page. |

## Articles and posts

| Where | Link | Notes |
| --- | --- | --- |
| DEV: introduction | [OKF Todo: a free, open-source task manager with OKF and MCP](https://dev.to/dalby/okf-todo-a-free-open-source-task-manager-with-okf-and-mcp-a4n) | Corrected to MIT on 13 November 2026 and updated to the current pitch on 2 December 2026. Links the demonstration kit (`demonstratio-kit/README.md`), so keep that path. The walkthrough article "Picking up a failed deployment the next morning" was deleted from DEV on 2 December 2026. |
| DEV: brief | [Safe AI write access to a local app depends on the application, not the prompt](https://dev.to/dalby/safe-ai-write-access-to-a-local-app-depends-on-the-application-not-the-prompt-21if) | Republished on 2 December 2026 from the dalby.md Technical Brief, with its canonical URL pointing to dalby.md. Update both together. The DEV account handle changed from `soeredalby` to `dalby` on 2 December 2026; old article addresses redirect. |
| LinkedIn | [Introduction post](https://www.linkedin.com/posts/sdalby_codex-activity-7493181791499907072-Xhwk) | On hold |
| Reddit | [r/localfirst](https://www.reddit.com/r/localfirst/comments/1vmm0ln/offline_todo_app_designed_to_work_directly_with/) · [r/ShowYourProduct](https://www.reddit.com/r/ShowYourProduct/comments/1wslb45/free_and_open_source_a_local_todo_manager/) · [r/opensourcealternative, 3 Oct](https://www.reddit.com/r/opensourcealternative/comments/1wwwasv/free_and_open_source_a_local_todo_manager/) · [r/opensourcealternative, 8 Oct](https://www.reddit.com/r/opensourcealternative/comments/1x0l3mu/free_and_open_source_a_local_todo_manager/) · [r/foss](https://www.reddit.com/r/foss/comments/1x0wkvs/free_and_open_source_a_local_todo_manager/) | Older posts; reply only with concrete updates |
| YouTube | [Excel-to-tasks video](https://youtu.be/cXIRZgOagrA) | Retired on 22 November 2026; unlist or remove it |

## Feeds

| Feed | Link | Carries |
| --- | --- | --- |
| dalby.md | [dalby.md/briefs/feed.xml](https://dalby.md/briefs/feed.xml) | Technical Briefs and OKF Todo releases |
| GitHub releases | [releases.atom](https://github.com/dalby-md/OKF-Todo/releases.atom) | Every GitHub release |

Both work in a feed reader without an account.

## On each release

1. Publish the GitHub release and, when applicable, the Store release.
2. Add the release to `content/releases/okf-todo.json` in the private
   DalbyWeb repository, so the release notes page and the dalby.md feed
   include it.
3. Bump `version` in `server.json` and publish it to the MCP Registry.
4. Check that Glama built and released the new version, or start a build under
   Admin → Dockerfile.
5. If the pitch, features, or platforms changed, update the project page, this
   README, and the directory listings above, then update this file.
