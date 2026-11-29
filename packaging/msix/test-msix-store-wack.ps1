<#
.SYNOPSIS
Runs the Windows App Certification Kit (WACK) against the Store MSIX built by
build-msix-store.ps1, and records the result next to the report.

.DESCRIPTION
This is the release gate in RELEASE-RUNBOOK.md: do not upload the Store package
unless this report says it passed. Run it from an elevated PowerShell window
(Run as administrator), because WACK installs and uninstalls the package while
it tests. The report and record are written under the ignored artifacts folder.

.EXAMPLE
.\packaging\msix\test-msix-store-wack.ps1 -Version 1.0.3.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$appCert = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\App Certification Kit\appcert.exe'
$package = Join-Path $repoRoot "artifacts\msix-store\output\Okf-Todo-$Version-win-x64-store.msix"
$reportDirectory = Join-Path $repoRoot "artifacts\msix-store\wack\$Version"
$report = Join-Path $reportDirectory "Okf-Todo-$Version-wack.xml"
$record = Join-Path $reportDirectory "Okf-Todo-$Version-wack-record.txt"

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this script from an elevated PowerShell window (Run as administrator).'
}
if (-not (Test-Path -LiteralPath $appCert -PathType Leaf)) {
    throw "Windows App Certification Kit not found at $appCert. Install the 'Windows App Certification Kit' component of the Windows SDK."
}
if (-not (Test-Path -LiteralPath $package -PathType Leaf)) {
    throw "Store package not found: $package. Build it first with .\packaging\msix\build-msix-store.ps1 -Version $Version"
}

New-Item -ItemType Directory -Path $reportDirectory -Force | Out-Null
if (Test-Path -LiteralPath $report) {
    Remove-Item -LiteralPath $report -Force
}

& $appCert reset
& $appCert test -appxpackagepath $package -reportoutputpath $report
if (-not (Test-Path -LiteralPath $report -PathType Leaf)) {
    throw "WACK did not write a report to $report."
}

[xml]$reportXml = Get-Content -LiteralPath $report -Raw
$result = $reportXml.DocumentElement.GetAttribute('OVERALL_RESULT')
if ([string]::IsNullOrWhiteSpace($result)) {
    $result = 'UNKNOWN (open the report to check)'
}

$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
$dirty = [bool](& git -C $repoRoot status --porcelain)
$kitVersion = (Get-Item -LiteralPath $appCert).VersionInfo.ProductVersion

@(
    "MSIX version: $Version"
    "Source commit: $commit$(if ($dirty) { ' (working tree had uncommitted changes)' })"
    "App Certification Kit version: $kitVersion"
    "Test date: $((Get-Date).ToString('yyyy-MM-dd HH:mm'))"
    "Result: $result"
    "Report: $report"
) | Set-Content -LiteralPath $record -Encoding utf8

Get-Content -LiteralPath $record
if ($result -ne 'PASS') {
    Write-Warning 'The package did not pass. Do not upload it; keep the report, fix the problem, rebuild and run this test again.'
    exit 1
}
