---
name: photino-packaging
description: Use when publishing, packaging, deploying, or troubleshooting release output for a Photino.NET desktop application. Not for crashes in a working publish (photino-diagnostics) or for the steps after a version is built, such as the GitHub release, Store and registries (release-follow-up).
---



For packaging/publish work:



1. Inspect:

  - .csproj

  - RuntimeIdentifier / RuntimeIdentifiers

  - self-contained vs framework-dependent publish

  - copied content files

  - native dependencies

  - appsettings files

  - working directory assumptions



2. Publish self-contained `win-x64` output. In OKF Todo, use `installer/build-installer.ps1`
  and `packaging/msix/build-msix-store.ps1`, which already publish that way, rather than a
  hand-written `dotnet publish` command.



3. Check that web assets are present in publish output.



4. Do not assume bin output and publish output are equivalent.



5. For a CI or release pipeline (OKF Todo uses GitHub Actions under `.github/workflows`):

  - identify artifact staging folder

  - identify final artifact contents

  - verify release pipeline uses the published folder, not source/bin by accident



Return:

- recommended publish command

- expected output folder

- files that must be included

- likely pipeline variable/path to check

