# Contributing to OKF Todo

Thanks for your interest in OKF Todo. Bug reports, ideas and small pull
requests are all welcome.

## Where to start

- **Report a bug or request a feature:** open an
  [issue](https://github.com/dalby-md/OKF-Todo/issues). Say what you did, what
  you expected and what happened, and include your OKF Todo version and how you
  installed it (Microsoft Store, installer or source).
- **Discuss where the project should go:** join the pinned
  [project-direction discussion](https://github.com/dalby-md/OKF-Todo/discussions/12).
- **Pick up a first task:** issues labelled
  [`good first issue`](https://github.com/dalby-md/OKF-Todo/labels/good%20first%20issue)
  are small and self-contained.

Before you start on a larger change, comment on its issue or open one, so we
can agree on the approach first.

## Build and test

You need the .NET 10 SDK (or a newer SDK with the .NET 10 runtime). See
[Requirements](README.md#requirements) for the platform webview.

From the repository root:

```powershell
dotnet build -c Release
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release
dotnet run --project .\Okf-Todo\Okf-Todo.csproj
```

Close OKF Todo before running the tests: `Okf-Todo.Tests` runs the service, MCP,
Playwright browser, and real Photino desktop GUI tests, and on Windows a second
copy of the desktop app exits at once while another copy is open.

The [development section of the README](README.md#development) covers browser
tests, installed-product tests and EF Core migrations.

## What a pull request needs

Keep each pull request to one change, and include in it everything that change
affects:

- **Tests** for the new or changed behavior.
- **Help:** a change to anything users see updates
  [docs/help/using-okf-todo.md](docs/help/using-okf-todo.md). The in-app Help
  is built from that file.
- **MCP:** for a new or changed feature, either expose it through the MCP
  server or say in the pull request why it stays desktop-only.
- **Database changes:** include a reviewed EF Core migration and regenerate
  the OKF bundle in [docs/okf/todo-database](docs/okf/todo-database/index.md).
  When a pull request changes the bundle, the
  [OKF bundle workflow](.github/workflows/okf-bundle.yml) checks its structure
  and links. It cannot tell whether the bundle still matches the database, so
  regenerating it is part of the change.
- **User data:** installing, updating or removing the app must never replace
  or delete a user's database.

[AGENTS.md](AGENTS.md) explains these rules in full. It is written for AI
coding assistants such as Codex and Claude Code, and you are welcome to use one.

## License

OKF Todo is released under the [MIT License](LICENSE). By contributing, you
agree that your contribution is released under the same license.
