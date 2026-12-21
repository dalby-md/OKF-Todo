---
name: photino-feature
description: Use when adding or changing a Photino.NET desktop feature involving C# host code, HTML/CSS/JavaScript UI, local assets, or JavaScript-to-.NET messaging.
---

# Photino Feature

When adding or changing a Photino desktop feature in OKF Todo:

1. Read `docs/PRD.md`, `docs/DATA_MODEL.md`, `docs/IMPLEMENTATION_PLAN.md`, and `GLOSSARY.md` first.
2. Identify the affected slice across:
   - C# services (`Okf-Todo/Services/`), `ApplicationCommandService`, and `BridgeMessageHandler` (keep business rules in services, use DI and `ILogger`, never `Console.WriteLine`, and use stable lookup `Code` values in logic).
   - Static frontend (`Okf-Todo/wwwroot/index.html`, `js/app.js`, `js/editor.js`, `css/app.css`, `css/dark-theme.css` — no npm or bundler).
   - MCP parity (`Okf-Todo/Mcp/*Tools.cs` + `docs/help/mcp-server.md`, or a concrete documented reason why the feature is desktop-only).
   - User-visible Help (`docs/help/using-okf-todo.md`), rebuilt so `wwwroot/help` output matches byte-for-byte.
3. Verify with:
   - `dotnet build -c Release`
   - `dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release`
4. Report changed files, manual verification steps, test results, and the MCP applicability decision.
