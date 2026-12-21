---
name: photino-diagnostics
description: Use when a Photino.NET app fails to build, start, load assets, show the UI, communicate between JavaScript and .NET, or behaves differently after publish.
---

# Photino Diagnostics

Diagnose in this order:

1. **Build problem:** inspect `Okf-Todo/Okf-Todo.csproj` (`net10.0`, copied `wwwroot` and `docs/help` items, embedded `Resources/wwwroot/.gitkeep` manifest anchor) and run `dotnet build -c Release`.
2. **Immediate silent exit (exit code `0`):** `Okf-Todo/Program.cs` enforces a per-database single-instance mutex (`OkfTodoSingleInstance` or `OkfTodoSingleInstance_<SHA256>`). Another desktop window using the same SQLite database path causes the new launch to exit immediately; pass an isolated `--database-path` (and `--preferences-path`) when testing alongside an open window. Also confirm `Resources/wwwroot/.gitkeep` is embedded so Photino's static file server initializes cleanly.
3. **Blank window / UI loading problem:**
   - Verify `wwwroot` HTML/CSS/JS/Help assets exist in the running `bin/` or `publish/` directory.
   - `http://localhost:<port>/index.html` is expected (Photino's local loopback static server).
   - Distinguish:
     - **Static server not ready:** no `GET /index.html` readiness response.
     - **WebView navigation hang:** readiness probe succeeds and `PhotinoWindow.Load(http://localhost:<port>/index.html?v=<timestamp>)` logs, with no `GET /index.html?v=...` request following.
     - **Bridge or frontend error:** HTML/CSS/JS load, followed by bridge timeout or JS error before `data-app-idle="true"`.
   - For inline `app://image/<id>` failures, inspect `PhotinoWindow.RegisterCustomSchemeHandler("app", ...)` in `Program.cs` and CSP rules.
4. **JavaScript / .NET bridge problem:** inspect envelope `messageId`, `type`, `payload` serialization in `BridgeMessageHandler` / `ApplicationCommandService`, and add `ILogger` diagnostics (never `Console.WriteLine`).
5. **Publish discrepancy:** compare `bin/` output against staged `publish/` output (`CopyToOutputDirectory` vs `CopyToPublishDirectory`).

Always report:
- most likely cause
- exact file or setting to inspect
- minimal fix
- command to verify
