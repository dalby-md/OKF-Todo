<#
.SYNOPSIS
    Runs Okf-Todo.InstalledContractTests against an installed folder, the Microsoft Store package, or a built installer.

.DESCRIPTION
    Resolves OKF_TODO_INSTALL_DIR to one of three Windows installation sources
    and executes Okf-Todo.InstalledContractTests:

      -Installer       Default Inno Setup path (%LOCALAPPDATA%\Programs\Okf-Todo),
                       or a custom directory supplied with -InstallDir.
      -MsStore         Installed Microsoft Store / MSIX package (SrenDalby.OKF-Todo).
      -BuiltInstaller  Silently installs the built Inno Setup setup executable
                       (building it first if missing or when -Rebuild is set),
                       then runs the contract tests against that installation.

    Also controls the interactive Photino + WebView2 desktop GUI test mode:

      Smoke (default)  Fast startup & single-instance smoke test only.
      -FullGui         16-chapter end-to-end GUI showcase at maximum speed (Fast).
      -Watch           16-chapter end-to-end GUI showcase at human-watchable speed
                       with live chapter HUD and control spotlight ring.

    Running this script with no parameters prints the available parameters,
    detected installations on this PC, and usage examples without running tests.

.EXAMPLE
    .\tools\run-installed-contract-tests.ps1

.EXAMPLE
    .\tools\run-installed-contract-tests.ps1 -Installer

.EXAMPLE
    .\tools\run-installed-contract-tests.ps1 -MsStore -FullGui

.EXAMPLE
    .\tools\run-installed-contract-tests.ps1 -MsStore -Watch -GuiOnly

.EXAMPLE
    .\tools\run-installed-contract-tests.ps1 -BuiltInstaller -Rebuild -FullGui
#>
[CmdletBinding()]
param(
    [switch] $Installer,

    [Alias('Store')]
    [switch] $MsStore,

    [switch] $BuiltInstaller,

    [string] $InstallDir,

    [string] $SetupExe,

    [switch] $Rebuild,

    [ValidateSet('Smoke', 'Fast', 'Watch')]
    [string] $GuiMode,

    [switch] $FullGui,

    [switch] $Watch,

    [ValidateRange(0, 10000)]
    [Nullable[int]] $GuiDelayMs,

    [Alias('ShowcaseOnly')]
    [switch] $GuiOnly,

    [ValidateSet('Release', 'Debug')]
    [string] $Configuration = 'Release',

    [switch] $SkipDesktopSmoke,

    [string] $Filter,

    [Alias('h')]
    [switch] $Help
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$appProjectPath = Join-Path $repoRoot 'Okf-Todo\Okf-Todo.csproj'
$testProjectPath = Join-Path $repoRoot 'Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj'
$buildInstallerScript = Join-Path $repoRoot 'installer\build-installer.ps1'
$storeIdentityPath = Join-Path $repoRoot 'packaging\msix\store-identity.psd1'
$defaultInstallerDir = Join-Path $env:LOCALAPPDATA 'Programs\Okf-Todo'

function Resolve-ProjectVersionPrefix([string] $projectPath) {
    if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
        return $null
    }

    [xml] $projectXml = [System.IO.File]::ReadAllText($projectPath, [System.Text.Encoding]::UTF8)
    $versionPrefix = @($projectXml.Project.PropertyGroup |
        ForEach-Object { $_.VersionPrefix } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }) |
        Select-Object -First 1

    if ([string]::IsNullOrWhiteSpace($versionPrefix)) {
        return $null
    }

    return $versionPrefix.Trim()
}

function Get-ExeVersionLabel([string] $dir) {
    if ([string]::IsNullOrWhiteSpace($dir)) {
        return $null
    }

    $exe = Join-Path $dir 'Okf-Todo.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
        return $null
    }

    $version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
    if ([string]::IsNullOrWhiteSpace($version)) {
        return 'present'
    }

    return "v$version"
}

function Find-StorePackage {
    $packageName = 'SrenDalby.OKF-Todo'
    if (Test-Path -LiteralPath $storeIdentityPath -PathType Leaf) {
        $identity = Import-PowerShellDataFile -LiteralPath $storeIdentityPath
        if (-not [string]::IsNullOrWhiteSpace($identity.PackageName)) {
            $packageName = $identity.PackageName
        }
    }

    try {
        $packages = @(Get-AppxPackage -Name $packageName -ErrorAction Stop)
        if ($packages.Count -eq 0) {
            $packages = @(Get-AppxPackage -ErrorAction Stop |
                Where-Object { $_.Name -like '*OKF-Todo*' -or $_.Name -like '*Okf*Todo*' })
        }

        return ($packages |
            Sort-Object {
                try { [version] $_.Version }
                catch { [version] '0.0.0.0' }
            } -Descending |
            Select-Object -First 1)
    }
    catch {
        return $null
    }
}

function Find-BuiltSetupExe([string] $versionPrefix) {
    $artifactInstallerDir = Join-Path $repoRoot 'artifacts\installer'
    if (-not (Test-Path -LiteralPath $artifactInstallerDir -PathType Container)) {
        return $null
    }

    if (-not [string]::IsNullOrWhiteSpace($versionPrefix)) {
        $expected = Join-Path $artifactInstallerDir "Okf-Todo-$versionPrefix-win-x64-setup.exe"
        if (Test-Path -LiteralPath $expected -PathType Leaf) {
            return $expected
        }
    }

    $latestVersioned = Get-ChildItem -LiteralPath $artifactInstallerDir -Filter 'Okf-Todo-*-win-x64-setup.exe' -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -ne $latestVersioned) {
        return $latestVersioned.FullName
    }

    $stableAlias = Join-Path $artifactInstallerDir 'Okf-Todo-win-x64-setup.exe'
    if (Test-Path -LiteralPath $stableAlias -PathType Leaf) {
        return $stableAlias
    }

    return $null
}

function Show-Usage {
    $versionPrefix = Resolve-ProjectVersionPrefix $appProjectPath
    $defaultExeLabel = Get-ExeVersionLabel $defaultInstallerDir
    $defaultStatus = if ($null -ne $defaultExeLabel) {
        "installed ($defaultExeLabel) at $defaultInstallerDir"
    }
    else {
        "not found at $defaultInstallerDir"
    }

    $storePkg = Find-StorePackage
    $storeStatus = if ($null -ne $storePkg -and -not [string]::IsNullOrWhiteSpace($storePkg.InstallLocation)) {
        "installed (v$($storePkg.Version)) at $($storePkg.InstallLocation)"
    }
    else {
        'not installed (or not accessible in current shell)'
    }

    $builtExe = Find-BuiltSetupExe $versionPrefix
    $builtStatus = if ($null -ne $builtExe) {
        "found at $builtExe"
    }
    else {
        'not built yet (-BuiltInstaller will build it automatically)'
    }

    $lines = @(
        'Run Okf-Todo.InstalledContractTests against a Windows installation of OKF Todo.'
        ''
        'Usage:'
        '  .\tools\run-installed-contract-tests.ps1 <target> [gui-mode] [options]'
        ''
        'Target parameters (choose one):'
        '  -Installer               Run against the default Inno Setup folder'
        "                           ($defaultInstallerDir),"
        '                           or the custom folder passed to -InstallDir.'
        '  -InstallDir <path>       Run against an existing installed folder (or set'
        '                           the target folder when combined with -BuiltInstaller).'
        '  -MsStore (-Store)        Run against the installed Microsoft Store / MSIX'
        '                           package (SrenDalby.OKF-Todo).'
        '  -BuiltInstaller          Silently install the built Inno Setup setup.exe'
        '                           (building it first if missing or with -Rebuild),'
        '                           then run the contract tests against it.'
        '  -SetupExe <path>         Silently install a specific *-setup.exe and test it'
        '                           (implies -BuiltInstaller).'
        ''
        'Interactive GUI modes:'
        '  -GuiMode <mode>          Smoke (default), Fast (full 16-chapter GUI tour at'
        '                           maximum speed), or Watch (human-watchable pace).'
        '  -FullGui                 Shortcut for -GuiMode Fast.'
        '  -Watch                   Shortcut for -GuiMode Watch (with live chapter HUD'
        '                           and control spotlight ring).'
        '  -GuiDelayMs <0..10000>   Step delay in ms for Watch mode (default: 550;'
        '                           implies -Watch when -GuiMode is omitted).'
        '  -GuiOnly (-ShowcaseOnly) Run only Category=DesktopShowcase (skips headless'
        '                           MCP/OKF/SQLite tests; defaults to Fast if no GUI'
        '                           mode was specified).'
        '  -SkipDesktopSmoke        Exclude Category=DesktopSmoke & DesktopShowcase'
        '                           (run headless MCP, OKF CLI, and SQLite checks only).'
        ''
        'Other options:'
        '  -Rebuild                 With -BuiltInstaller, run installer\build-installer.ps1'
        '                           even if a built setup.exe already exists.'
        '  -Configuration <cfg>     Test/build configuration: Release (default) or Debug.'
        '  -Filter <expression>     Pass an xUnit --filter expression to dotnet test.'
        '  -Help (-h)               Show this parameter summary and exit.'
        ''
        'Detected on this machine:'
        "  Installer path : $defaultStatus"
        "  MS Store path  : $storeStatus"
        "  Built installer: $builtStatus"
        ''
        'Examples:'
        '  .\tools\run-installed-contract-tests.ps1 -Installer'
        '  .\tools\run-installed-contract-tests.ps1 -MsStore -FullGui'
        '  .\tools\run-installed-contract-tests.ps1 -MsStore -Watch -GuiOnly'
        '  .\tools\run-installed-contract-tests.ps1 -MsStore -Watch -GuiDelayMs 800 -GuiOnly'
        '  .\tools\run-installed-contract-tests.ps1 -BuiltInstaller -Rebuild -FullGui'
        '  .\tools\run-installed-contract-tests.ps1 -MsStore -SkipDesktopSmoke'
    )

    $lines | ForEach-Object { Write-Host $_ }
}

function Assert-ValidInstallationRoot([string] $rootPath) {
    $exePath = Join-Path $rootPath 'Okf-Todo.exe'
    $okfEntryPath = Join-Path $rootPath 'okf\todo-database\index.md'

    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) {
        throw "Okf-Todo.exe was not found at '$exePath'."
    }
    if (-not (Test-Path -LiteralPath $okfEntryPath -PathType Leaf)) {
        throw "Installed OKF entry point was not found at '$okfEntryPath'."
    }
}

function Resolve-FullPath([string] $pathValue) {
    if ([System.IO.Path]::IsPathRooted($pathValue)) {
        return [System.IO.Path]::GetFullPath($pathValue)
    }

    return [System.IO.Path]::GetFullPath((Join-Path (Get-Location).ProviderPath $pathValue))
}

if ($Help -or $PSBoundParameters.Count -eq 0) {
    Show-Usage
    exit 0
}

$useBuiltInstaller = $BuiltInstaller -or (-not [string]::IsNullOrWhiteSpace($SetupExe))
$useMsStore = [bool] $MsStore
$useInstallerPath = $Installer -or (-not [string]::IsNullOrWhiteSpace($InstallDir) -and -not $useBuiltInstaller -and -not $useMsStore)

$selectedModeCount = @($useInstallerPath, $useMsStore, $useBuiltInstaller | Where-Object { $_ }).Count
if ($selectedModeCount -eq 0) {
    Write-Warning 'Specify a target parameter: -Installer, -InstallDir <path>, -MsStore, or -BuiltInstaller.'
    Write-Host ''
    Show-Usage
    exit 1
}

if ($selectedModeCount -gt 1 -or ($Installer -and $useBuiltInstaller) -or ($useMsStore -and -not [string]::IsNullOrWhiteSpace($InstallDir))) {
    throw 'Choose only one target mode: -Installer (or -InstallDir), -MsStore, or -BuiltInstaller.'
}

if ($Rebuild -and -not $useBuiltInstaller) {
    throw '-Rebuild can only be used with -BuiltInstaller.'
}

if ($Rebuild -and -not [string]::IsNullOrWhiteSpace($SetupExe)) {
    throw '-Rebuild builds the repository installer and cannot be combined with a custom -SetupExe.'
}

if ($FullGui -and $Watch) {
    throw 'Choose either -FullGui (Fast) or -Watch, not both.'
}

if (-not [string]::IsNullOrWhiteSpace($GuiMode) -and ($FullGui -or $Watch)) {
    throw 'Use either -GuiMode <Smoke|Fast|Watch> or the -FullGui / -Watch shortcut switches, not both.'
}

$resolvedGuiMode = if (-not [string]::IsNullOrWhiteSpace($GuiMode)) {
    $GuiMode
}
elseif ($Watch) {
    'Watch'
}
elseif ($FullGui) {
    'Fast'
}
elseif ($null -ne $GuiDelayMs) {
    'Watch'
}
elseif ($GuiOnly) {
    'Fast'
}
else {
    'Smoke'
}

if ($GuiOnly -and $resolvedGuiMode -eq 'Smoke') {
    throw '-GuiOnly runs Category=DesktopShowcase and requires -FullGui (-GuiMode Fast) or -Watch (-GuiMode Watch).'
}

if ($SkipDesktopSmoke -and ($resolvedGuiMode -ne 'Smoke' -or $GuiOnly)) {
    throw '-SkipDesktopSmoke cannot be combined with -FullGui, -Watch, -GuiOnly, or -GuiMode Fast/Watch.'
}

if ($null -ne $GuiDelayMs -and $resolvedGuiMode -ne 'Watch') {
    throw '-GuiDelayMs applies only to Watch mode (-Watch or -GuiMode Watch).'
}

if (-not (Test-Path -LiteralPath $testProjectPath -PathType Leaf)) {
    throw "Installed contract test project not found: $testProjectPath"
}

$targetInstallDir = $null
$modeLabel = $null

if ($useInstallerPath) {
    $targetInstallDir = if (-not [string]::IsNullOrWhiteSpace($InstallDir)) {
        Resolve-FullPath $InstallDir
    }
    else {
        $defaultInstallerDir
    }
    $modeLabel = 'Installer path'
}
elseif ($useMsStore) {
    $package = Find-StorePackage
    if ($null -eq $package -or [string]::IsNullOrWhiteSpace($package.InstallLocation)) {
        throw 'Microsoft Store / MSIX package for OKF Todo (SrenDalby.OKF-Todo) was not found. Install OKF Todo from the Microsoft Store or use -Installer / -BuiltInstaller.'
    }
    $targetInstallDir = $package.InstallLocation
    $modeLabel = "Microsoft Store package ($($package.Name) v$($package.Version))"
}
elseif ($useBuiltInstaller) {
    $versionPrefix = Resolve-ProjectVersionPrefix $appProjectPath
    $resolvedSetupExe = $null

    if (-not [string]::IsNullOrWhiteSpace($SetupExe)) {
        $resolvedSetupExe = Resolve-FullPath $SetupExe
        if (-not (Test-Path -LiteralPath $resolvedSetupExe -PathType Leaf)) {
            throw "Setup executable not found: $resolvedSetupExe"
        }
    }
    else {
        $existingSetupExe = if ($Rebuild) { $null } else { Find-BuiltSetupExe $versionPrefix }
        if ($null -eq $existingSetupExe) {
            if (-not (Test-Path -LiteralPath $buildInstallerScript -PathType Leaf)) {
                throw "Installer build script not found: $buildInstallerScript"
            }
            Write-Host "Building Inno Setup installer ($Configuration)..."
            $buildArgs = @{ Configuration = $Configuration }
            if (-not [string]::IsNullOrWhiteSpace($versionPrefix)) {
                $buildArgs['Version'] = $versionPrefix
            }
            & $buildInstallerScript @buildArgs
            if ($LASTEXITCODE -ne 0) {
                throw "build-installer.ps1 failed with exit code $LASTEXITCODE."
            }
            $existingSetupExe = Find-BuiltSetupExe $versionPrefix
        }

        if ($null -eq $existingSetupExe -or -not (Test-Path -LiteralPath $existingSetupExe -PathType Leaf)) {
            throw 'Built setup executable was not found under artifacts\installer.'
        }
        $resolvedSetupExe = $existingSetupExe
    }

    $targetInstallDir = if (-not [string]::IsNullOrWhiteSpace($InstallDir)) {
        Resolve-FullPath $InstallDir
    }
    else {
        $defaultInstallerDir
    }

    $targetPrefix = $targetInstallDir.TrimEnd('\')
    $runningFromTarget = @(Get-Process -Name 'Okf-Todo' -ErrorAction SilentlyContinue | Where-Object {
        try {
            $null -ne $_.Path -and (
                $_.Path -ieq (Join-Path $targetPrefix 'Okf-Todo.exe') -or
                $_.Path.StartsWith($targetPrefix + '\', [System.StringComparison]::OrdinalIgnoreCase)
            )
        }
        catch {
            $false
        }
    })
    if ($runningFromTarget.Count -gt 0) {
        $pids = ($runningFromTarget | ForEach-Object { $_.Id }) -join ', '
        throw "Okf-Todo.exe is currently running from '$targetInstallDir' (PID: $pids). Close the OKF Todo window or stop any MCP session using that executable before installing over it."
    }

    $installLog = Join-Path ([System.IO.Path]::GetTempPath()) ("okf-todo-install-{0}.log" -f [guid]::NewGuid().ToString('N'))
    $setupArguments = @(
        '/VERYSILENT'
        '/SUPPRESSMSGBOXES'
        '/NORESTART'
        "/LOG=`"$installLog`""
    )
    if (-not [string]::IsNullOrWhiteSpace($InstallDir)) {
        $setupArguments += "/DIR=`"$targetInstallDir`""
    }

    Write-Host "Installing $resolvedSetupExe -> $targetInstallDir ..."
    $setupProcess = Start-Process -FilePath $resolvedSetupExe -ArgumentList $setupArguments -Wait -PassThru -NoNewWindow
    if ($setupProcess.ExitCode -ne 0) {
        $logTail = if (Test-Path -LiteralPath $installLog -PathType Leaf) {
            (Get-Content -LiteralPath $installLog -Tail 40) -join [Environment]::NewLine
        }
        else {
            "(log file not written: $installLog)"
        }
        throw "Silent install failed with exit code $($setupProcess.ExitCode):$([Environment]::NewLine)$logTail"
    }
    if (Test-Path -LiteralPath $installLog -PathType Leaf) {
        Remove-Item -LiteralPath $installLog -Force -ErrorAction SilentlyContinue
    }

    $modeLabel = "Built installer ($(Split-Path -Leaf $resolvedSetupExe))"
}

Assert-ValidInstallationRoot $targetInstallDir

$exeVersion = Get-ExeVersionLabel $targetInstallDir
$guiModeSummary = if ($resolvedGuiMode -eq 'Watch') {
    $delayText = if ($null -ne $GuiDelayMs) { "$GuiDelayMs ms" } else { '550 ms default' }
    "Watch (16-chapter interactive GUI tour, $delayText step delay)"
}
elseif ($resolvedGuiMode -eq 'Fast') {
    'Fast (16-chapter interactive GUI tour, 0 ms delay)'
}
elseif ($SkipDesktopSmoke) {
    'None (DesktopSmoke & DesktopShowcase excluded)'
}
else {
    'Smoke (startup & single-instance check)'
}

Write-Host "Target mode           : $modeLabel"
Write-Host "OKF_TODO_INSTALL_DIR  : $targetInstallDir ($exeVersion)"
Write-Host "Interactive GUI mode  : $guiModeSummary"

$filterClauses = New-Object System.Collections.Generic.List[string]
if ($GuiOnly) {
    $filterClauses.Add('Category=DesktopShowcase')
}
if ($SkipDesktopSmoke) {
    $filterClauses.Add('Category!=DesktopSmoke')
    $filterClauses.Add('Category!=DesktopShowcase')
}
if (-not [string]::IsNullOrWhiteSpace($Filter)) {
    $filterClauses.Add("($Filter)")
}
$effectiveFilter = $filterClauses -join '&'

if (-not $SkipDesktopSmoke -and $effectiveFilter -notmatch 'Category!=DesktopSmoke') {
    $openWindows = @(Get-Process -Name 'Okf-Todo' -ErrorAction SilentlyContinue | Where-Object {
        try { $_.MainWindowHandle -ne [IntPtr]::Zero }
        catch { $false }
    })
    if ($openWindows.Count -gt 0) {
        Write-Warning 'OKF Todo can stay open. Changes to personal data or settings during a desktop test will fail its isolation check.'
    }
}

$dotnetArgs = @(
    'test'
    $testProjectPath
    '-c'
    $Configuration
)
if (-not [string]::IsNullOrWhiteSpace($effectiveFilter)) {
    $dotnetArgs += @('--filter', $effectiveFilter)
}

$previousInstallDir = $env:OKF_TODO_INSTALL_DIR
$previousGuiMode = $env:OKF_TODO_GUI_MODE
$previousGuiDelayMs = $env:OKF_TODO_GUI_DELAY_MS
try {
    $env:OKF_TODO_INSTALL_DIR = $targetInstallDir
    $env:OKF_TODO_GUI_MODE = $resolvedGuiMode
    if ($null -ne $GuiDelayMs) {
        $env:OKF_TODO_GUI_DELAY_MS = [string] $GuiDelayMs
    }
    else {
        Remove-Item Env:\OKF_TODO_GUI_DELAY_MS -ErrorAction SilentlyContinue
    }

    Write-Host "Running: dotnet $($dotnetArgs -join ' ')"
    & dotnet @dotnetArgs
    exit $LASTEXITCODE
}
finally {
    $env:OKF_TODO_INSTALL_DIR = $previousInstallDir
    $env:OKF_TODO_GUI_MODE = $previousGuiMode
    $env:OKF_TODO_GUI_DELAY_MS = $previousGuiDelayMs
}
