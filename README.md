<p align="right">
  🌐 <strong>English</strong> | <a href="README.fr.md">Français</a>
</p>

# BudgetManager

A personal budget management application.

I started this project to deepen my understanding of Clean Architecture and Domain-Driven Design. For an application of this size, I've balanced architectural guidance with simplicity and readability. Some technical choices therefore depart from strict interpretations of these approaches.

## Project status

The solution includes Domain, Application, Infrastructure and Web (MVC / Razor Pages), along with unit and integration tests.

The Web layer uses ASP.NET Core Identity for authentication, profile management, email confirmation, password recovery and two-factor authentication.

The [budget page](docs/en/web.md#budget-page) shows expenses, income and net balances, and lets authorized users manage and reorder categories and transactions. It supports transfers to and from external accounts and summarizes the bank operations derived from the budget.

The [home page](docs/en/web.md#home) shows each followed budget separately with forecast totals and five customizable widgets, including savings analysis.

## Documentation

- [Architecture](docs/en/architecture.md)
- [Domain](docs/en/domain.md)
- [Application](docs/en/application.md)
- [Infrastructure](docs/en/infrastructure.md)
- [Web](docs/en/web.md)
- [Testing](docs/en/testing.md)
- [Test coverage](docs/en/tests_coverage.md)
- [Architectural decisions](docs/en/decisions.md)
- [Development conventions](docs/en/conventions.md)
- [Tools and commands](docs/en/tools.md)

## Prerequisites

- .NET 10 SDK
- Docker for `BudgetManager.Infrastructure.Tests` by default, or a SQL Server instance specified through `BUDGETMANAGER_SQLSERVER_CONNECTION`
- Node.js LTS and npm for `BudgetManager.Web.JsTests`

On Windows, we recommend Docker Desktop with the WSL 2 backend. See [Testing](docs/en/testing.md) for installation and verification instructions.

Run `tools\configure_desktop.bat` to set up a development workstation automatically. See [Tools and commands](docs/en/tools.md) for the available scripts and commands.

## Build and test

```bash
dotnet restore BudgetManager.sln
dotnet build BudgetManager.sln --configuration Release --no-restore
dotnet test --solution BudgetManager.sln --configuration Release --no-build
```

- Domain tests live in `tests/BudgetManager.Domain.Tests`.
- Application tests live in `tests/BudgetManager.Application.Tests`.
- Infrastructure tests in `tests/BudgetManager.Infrastructure.Tests` use Testcontainers by default. Set `BUDGETMANAGER_SQLSERVER_CONNECTION` to reuse an existing SQL Server instance.
- C# Web tests in `tests/BudgetManager.Web.Tests` run without Docker.
- [JavaScript tests](tests/BudgetManager.Web.JsTests/README.md) in `tests/BudgetManager.Web.JsTests` use Vitest with jsdom.

## Continuous integration

On every push to `main` or `master` and every pull request, `.github/workflows/ci.yml` restores .NET and npm dependencies, builds the solution and runs both .NET **and JavaScript** tests.

GitHub Actions publishes the .NET results from `TestResults` and the Vitest coverage report as artifacts.

The [Mutation tests](.github/workflows/mutation-tests.yml) workflow runs Stryker.NET in parallel for Domain, Application, Infrastructure and Web on pull requests targeting `main`, every five commits on `main` and on manual runs. Each layer requires a mutation score of at least **95%**. Infrastructure and Web mutation tests run without Docker or SQL Server. See [triggers and reports](docs/en/testing.md#strykernet-in-github-actions).

### Targeted tests

Use `tools\test_solution.bat` with any combination of `--domain`, `--application`, `--infrastructure`, `--web` and `--js` to select test groups.

```bat
tools\test_solution.bat --js
tools\test_solution.bat --web --js --no-open
```

Without selectors, the script runs every group.

Test output is summarized by default. Use `--verbose` to display the full test
logs, including Docker and SQL Server output. Full logs are shown automatically
if a test command fails.

To measure how well tests detect code changes, run `tools\mutation_test_solution.bat` with `--domain`, `--application`, `--infrastructure` or `--web`. Infrastructure and Web mutation tests run without Docker or SQL Server. See [mutation testing with Stryker.NET](docs/en/testing.md#mutation-testing-with-strykernet).
