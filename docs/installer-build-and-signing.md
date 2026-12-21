# Windows installer: build, sign, and publish

`installer/build-installer.ps1` builds the Windows Inno Setup `.exe` installer
(unsigned for local testing, or Authenticode-signed with the Certum certificate
for public releases), and `installer/publish-github-release.ps1` publishes a
built installer to GitHub Releases.

> These scripts build the Inno Setup installer, not the Microsoft Store `.msix`
> package. See [Microsoft Store package and release runbook](../packaging/msix/STORE.md)
> for Store packaging (Microsoft signs the Store `.msix` after certification).

Run all commands below from the repository root. See
[Maintainer workstation setup](workstation-setup.md) for prerequisites.

## Scripts

| Goal | Script |
| --- | --- |
| Build (and optionally sign) the Windows installer | `installer/build-installer.ps1` (`installer/build-installer.cmd` from `cmd.exe`) |
| Create or publish a GitHub Release from a built installer | `installer/publish-github-release.ps1` |

`build-installer.ps1` loads `packaging/packaging-safety.ps1` and fails if any
SQLite database enters the staged payload or if `installer/Okf-Todo.iss`
references the user database directory.

## Build an unsigned installer

The Windows installer is a self-contained `win-x64` Inno Setup package that
installs the unified desktop/CLI/MCP `Okf-Todo.exe` and the `okf\todo-database`
context bundle.

When `-Version` is omitted, `build-installer.ps1` reads `<VersionPrefix>` from
`Okf-Todo/Okf-Todo.csproj` automatically:

```powershell
.\installer\build-installer.ps1
```

Or pass an explicit three-part version (in PowerShell or `cmd.exe`):

```powershell
.\installer\build-installer.ps1 -Version 1.0.6
```

```cmd
installer\build-installer.cmd -Version 1.0.6
```

The installer is written to:

```text
artifacts\installer\Okf-Todo-<version>-win-x64-setup.exe
```

To stage and safety-check the published payload (`artifacts\installer\staging\core`
and `artifacts\installer\staging\okf`) without compiling the Inno Setup `.exe`,
add `-SkipInstallerCompile`:

```powershell
.\installer\build-installer.ps1 -SkipInstallerCompile
```

## Remember the thumbprint

The certificate thumbprint identifies your public code-signing certificate (it
is not a private key or PIN). Save it once as a user environment variable:

```powershell
[Environment]::SetEnvironmentVariable(
  'OKF_TODO_SIGNING_CERTIFICATE_THUMBPRINT',
  '<your-current-certificate-thumbprint>',
  'User')
```

Never commit private keys, `.pfx`/`.p12` files, SimplySign tokens, PINs,
activation codes, passwords, or `.cer`/`.pem` exports to the repository.

## Build a signed installer

Connect SimplySign Desktop so the Certum certificate appears in
`Cert:\CurrentUser\My`, then build and sign both `Okf-Todo.exe` and the final
setup `.exe` (`build-installer.ps1` defaults `-TimestampUrl` to
`https://timestamp.digicert.com`; override `-TimestampUrl` only if needed):

```powershell
$version = '1.0.6'
$signTool = 'C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe'
$thumbprint = [Environment]::GetEnvironmentVariable(
  'OKF_TODO_SIGNING_CERTIFICATE_THUMBPRINT',
  'User')
if ([string]::IsNullOrWhiteSpace($thumbprint)) {
  throw 'The signing certificate thumbprint is not configured.'
}

.\installer\build-installer.ps1 `
  -Version $version `
  -SignToolPath $signTool `
  -CertificateThumbprint $thumbprint
```

Verify the installer's Authenticode signature before publishing
(`publish-github-release.ps1` generates SHA-256 checksums, not signatures):

```powershell
$installerPath = ".\artifacts\installer\Okf-Todo-$version-win-x64-setup.exe"
$signature = Get-AuthenticodeSignature -LiteralPath $installerPath
if ($signature.Status -ne 'Valid' -or
    $signature.SignerCertificate.Thumbprint -ne $thumbprint) {
  throw 'The installer does not have a valid signature from the selected certificate.'
}
```

## Coordinate a Store and GitHub release

1. **Build the Store `.msix` before building the Inno Setup installer.**
   `packaging/msix/build-msix-store.ps1` calls
   `build-installer.ps1 -SkipInstallerCompile` to stage its payload, which
   empties `artifacts\installer` and would delete an earlier setup `.exe`.
2. Run the full built-code suite (`dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release`),
   complete [Build a signed installer](#build-a-signed-installer) and verify its
   signature, install that candidate build, and run
   `dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release`
   (see [Pre-Release Rules](../README.md#pre-release-rules)).
3. From a clean working tree on the exact release commit, create a GitHub draft
   release:

   ```powershell
   .\installer\publish-github-release.ps1 `
     -Version 1.0.6 `
     -Tag v1.0.6 `
     -Title 'OKF Todo 1.0.6' `
     -NotesFile docs\release-notes\v1.0.6.md `
     -Draft
   ```

   The script refuses a dirty working tree, copies the versioned installer to
   the stable asset name `Okf-Todo-win-x64-setup.exe`, writes `.sha256`
   checksums for both filenames, uploads all four files, and leaves the release
   as an unpublished draft while Store certification runs.
4. Once Partner Center certifies the Store submission (see
   [Microsoft Store package and release runbook](../packaging/msix/STORE.md)),
   publish the Store submission and immediately publish the GitHub draft as
   **Latest**:

   ```powershell
   .\installer\publish-github-release.ps1 `
     -Tag v1.0.6 `
     -PublishDraft `
     -Latest
   ```
