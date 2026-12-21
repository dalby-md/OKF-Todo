## Summary

- What changed and why:

## Checklist

- [ ] User-visible desktop, OKF, or MCP changes update the matching guide under `docs/help/` and rebuild `Okf-Todo` so `wwwroot/help` stays synchronized.
- [ ] Database schema changes include a reviewed EF Core migration and a regenerated, validated `docs/okf/todo-database` bundle.
- [ ] New or changed capabilities include an explicit MCP applicability decision (exposed with tests and `docs/help/mcp-server.md` updates, or documented as desktop-only for a concrete reason).
- [ ] Skill edits under `.agents/skills` are synchronized to `.claude/skills` via `.\tools\sync-claude-skills.ps1`.
- [ ] `dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release` passes.
