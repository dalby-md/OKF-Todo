$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$previousOutput = $env:OKF_SCREENSHOT_OUTPUT
try {
    $env:OKF_SCREENSHOT_OUTPUT = $PSScriptRoot
    dotnet test (Join-Path $repoRoot 'Okf-Todo.UiTests/Okf-Todo.UiTests.csproj') -c Release --no-restore -p:ScreenshotCapture=true --filter 'FullyQualifiedName~CaptureProductScreenshots|FullyQualifiedName~CaptureMarkdownEditorScreenshot|FullyQualifiedName~CaptureOkfPromptScreenshot'
    if ($LASTEXITCODE -ne 0) { throw 'Screenshot capture failed.' }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '01-task-workspace.png') -Destination (Join-Path $PSScriptRoot '../okf-todo-task-workspace.png')
    Move-Item -LiteralPath (Join-Path $PSScriptRoot 'okf-path.png') -Destination (Join-Path $PSScriptRoot '../okf-path.png') -Force
} finally {
    $env:OKF_SCREENSHOT_OUTPUT = $previousOutput
}
