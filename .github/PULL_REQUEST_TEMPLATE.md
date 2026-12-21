## Summary

- What changed and why:

## Checklist

- [ ] Desktop UI changes update `docs/help/using-okf-todo.md` and rebuild `Okf-Todo` so `wwwroot/help` stays synchronized.
- [ ] Database schema changes include a reviewed EF Core migration and a regenerated, validated `docs/okf/todo-database` bundle.
- [ ] New or changed capabilities include an explicit MCP applicability decision (exposed with tests and `docs/help/mcp-server.md` updates, or documented as desktop-only for a concrete reason).
- [ ] `dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release` passes.
