---
name: photino-packaging
description: Use when publishing, packaging, deploying, or troubleshooting release output for a Photino.NET desktop application. Not for crashes in a working publish (photino-diagnostics) or for the steps after a version is built, such as the GitHub release, Store and registries (release-follow-up).
---

# Photino Packaging

For packaging and publish work:

1. Inspect:
   - `Okf-Todo/Okf-Todo.csproj` (`TargetFramework`, `RuntimeIdentifier`, self-contained vs framework-dependent settings, copied content files, and embedded `Resources/wwwroot/.gitkeep`)
   - `Okf-Todo/lookup-seed.json`, canonical Help copies (`docs/help/*.md` → `wwwroot/help`), and native dependencies
   - `packaging/packaging-safety.ps1` (enforces zero SQLite database files in staged payloads and no user-database management in `installer/Okf-Todo.iss`)
   - working directory assumptions

2. Publish self-contained `win-x64` output using `installer/build-installer.ps1` and `packaging/msix/build-msix-store.ps1` (build Store MSIX first, because staging resets `artifacts\installer`), rather than a hand-written `dotnet publish` command.

3. Confirm `wwwroot` static assets, all three `wwwroot/help/*.md` files, `THIRD-PARTY-NOTICES.md`, `integration\mcp-config.json`, and `okf\todo-database` are present in the staged output. Do not assume `bin/` output and `publish/` output are equivalent.

4. For GitHub Actions workflows (`.github/workflows/`), verify staging directories and confirm no workflow packages `bin/` or developer databases by mistake.

Return:
- recommended build/packaging script command
- expected artifact path
- required payload files verified
- any packaging-safety or CI path to check
