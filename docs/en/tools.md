<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/tools.md">Français</a>
</p>

# Tools and commands

[← Back to README](../../README.md)

---

## Purpose

The `tools` directory contains scripts for setting up a workstation, maintaining the solution, running tests and creating code review archives. Run them from the solution root.

```text
tools
├── clean_solution.bat
├── compress_solution.bat
├── configure_desktop.bat
├── mutation_test_solution.bat
├── restore_solution.bat
└── test_solution.bat
```

This page is the reference for commonly used project commands.

# Development workstation setup

## `configure_desktop.bat`

`tools/configure_desktop.bat` prepares a Windows workstation for BudgetManager development and testing. It checks for the following components and installs missing ones.

- Git
- .NET 10 SDK
- A .NET 10-compatible global `dotnet-ef` tool
- LibMan (`Microsoft.Web.LibraryManager.Cli`)
- ReportGenerator (`dotnet-reportgenerator-globaltool`)
- Stryker.NET (`dotnet-stryker`), restored and checked as a local tool from `dotnet-tools.json`
- Node.js LTS and npm
- WSL 2
- Docker Desktop

The script uses WinGet for automatic installation. It reports whether Visual Studio is installed and leaves installation to you. It also updates the user `PATH` for detected or newly installed tools.

The SDK includes `dotnet restore`, `dotnet build`, `dotnet test`, `dotnet run`, `dotnet clean`, `dotnet publish`, `dotnet watch` and `dotnet format`. These commands require no additional global tools.

When elevation is necessary, the script restarts as administrator and leaves the elevated console open so you can review the results. Rerunning the script skips installed components.

```bat
tools\configure_desktop.bat
```

Restart open terminals and Visual Studio after installation or `PATH` changes. If you just enabled WSL, Windows may need a restart before Docker can run.

# Restoring dependencies

## `restore_solution.bat`

`tools/restore_solution.bat` restores NuGet packages for `BudgetManager.sln`, then client libraries from `src/BudgetManager.Web/libman.json`. Use `mutation_test_solution.bat` for Stryker.NET and either `configure_desktop.bat` or the JavaScript group of `test_solution.bat` for npm dependencies.

```bat
tools\restore_solution.bat
```

The script requires the .NET SDK and the global LibMan tool (`Microsoft.Web.LibraryManager.Cli`). `tools/configure_desktop.bat` checks or installs both.

Client libraries are restored to the following directory.

```text
src\BudgetManager.Web\wwwroot\lib
```

Run this after cloning the repository or clearing local dependencies.

# Cleaning the solution

## `clean_solution.bat`

`tools/clean_solution.bat` recursively removes these temporary and generated directories.

```text
bin
obj
packages
.vs
TestResults
tests_results
```

**Copy any reports you want to keep outside the affected directories first.** The script also removes `mutation_results` at the repository root, including Stryker.NET HTML and JSON reports.

The script uses Windows PowerShell and checks for `BudgetManager.sln` before deleting anything. It skips `.git`, `node_modules` and reparse points such as junctions. It preserves the Vitest report in `tests\BudgetManager.Web.JsTests\coverage`. Deletion failures return a nonzero exit code.

```bat
tools\clean_solution.bat
```

Use this before archiving, after major dependency changes or when local build artifacts cause inconsistent behavior.

# Archiving the solution

## `compress_solution.bat`

`tools/compress_solution.bat` creates this archive.

```text
tmp\BudgetManager.zip
```

It includes solution files allowed by `.gitignore` and skips traversal of ignored directories such as `.vs`, `bin`, `obj` and `tmp`. It also works before Git initialization.

Run without exclusions to include the full solution.

```bat
tools\compress_solution.bat
```

Pass a project name to exclude it.

```bat
tools\compress_solution.bat BudgetManager.Web
```

You can exclude multiple projects in one command.

```bat
tools\compress_solution.bat BudgetManager.Application BudgetManager.Web
```

For each excluded project, the script skips `src\<Project>` and its corresponding `tests\<Project>.Tests` directory if present. It removes both projects from the archived copy of `BudgetManager.sln`. The original solution file remains unchanged. This is useful for focused code reviews.

# Tests and coverage

## `test_solution.bat`

`tools/test_solution.bat` accepts any combination of `--domain`, `--application`, `--infrastructure`, `--web` and `--js`. With no selector or with `--all`, it runs all five groups. Run Stryker.NET separately.

- For .NET groups, the script replaces `tests_results`, restores NuGet and LibMan, builds and runs selected tests and merges Cobertura reports with ReportGenerator. It installs ReportGenerator if needed and opens the HTML report unless you pass `--no-open`.
- For JavaScript, it replaces the Vitest report, restores dependencies with `npm ci`, runs tests and checks V8 coverage.

Test output is summarized by default to keep the console readable. Full logs are
shown automatically if a test command fails. Pass `--verbose` to display all
test output while it runs, including Docker and SQL Server logs.

Run the full suite with the default settings.

```bat
tools\test_solution.bat
```

Generate reports without opening them automatically.

```bat
tools\test_solution.bat --no-open
```

With Docker running, include Chromium scenarios in the consolidated report.

```bat
tools\test_solution.bat --with-browser --no-open
```

To display the full test output, use `--verbose`:

```bat
tools\test_solution.bat --infrastructure --verbose
```

The script uses the usual LibMan restore, builds the Infrastructure project, prepares Chromium with Playwright and enables browser tests. With selectors, this option adds Infrastructure to the selected groups.

Results go to the following directory.

```text
tests_results
├── test_runs
└── coverage_report
```

The main .NET HTML coverage report is here.

```text
tests_results\coverage_report\index.html
```

Vitest writes the JavaScript coverage report here.

```text
tests\BudgetManager.Web.JsTests\coverage\index.html
```

ReportGenerator consolidates .NET coverage separately from Vitest/V8 JavaScript coverage. The script checks `coverage-summary.json` and fails if no production JavaScript lines were instrumented.

Infrastructure tests use Testcontainers by default and require a Docker engine. Set `BUDGETMANAGER_SQLSERVER_CONNECTION` to use an existing SQL Server instance.

To generate TRX results and Cobertura coverage directly without `tools/test_solution.bat`, run the following command.

```powershell
dotnet test --solution BudgetManager.sln --results-directory .\tmp -- --report-xunit-trx --coverlet --coverlet-output-format cobertura --coverlet-include "[BudgetManager.*]*"
```

Microsoft.Testing.Platform writes a TRX file and a Cobertura report per test project under `tmp`.

## `mutation_test_solution.bat`

The script restores the Stryker.NET version pinned in the repository root manifest. It requires the .NET 10 SDK or another SDK targeting `net10.0`, the .NET 10 runtime and NuGet access for the first restore. Node.js and Docker are unnecessary.

```bat
tools\mutation_test_solution.bat --check
tools\mutation_test_solution.bat --domain
tools\mutation_test_solution.bat --application
tools\mutation_test_solution.bat --infrastructure
tools\mutation_test_solution.bat --web
```

`--check` verifies restore and startup without running mutations. `configure_desktop.bat` calls this check. With no arguments the script defaults to `--domain`. Use `--help` to list options.

Choose one layer per command. The script returns Stryker's exit code. The latest reports for the selected layer remain in `mutation_results\<layer>\reports\`, where `<layer>` is `domain`, `application`, `infrastructure` or `web`. Git ignores these folders. `test_solution.bat` preserves them and [`clean_solution.bat`](#clean_solutionbat) removes them.

For Infrastructure the script runs Stryker from the target project with `InfrastructureMutationTests=true` to enable [fast mode without SQL Server](testing.md#mutation-testing-with-strykernet).

The [GitHub Actions workflow](testing.md#strykernet-in-github-actions) enforces a 95% mutation score for Domain, Application, Infrastructure and Web. The local script produces reports for diagnosis. `test_solution.bat --infrastructure` runs SQL integration tests using Testcontainers by default. See [interpreting mutation reports](testing.md#mutation-testing-with-strykernet).

# Entity Framework Core and migrations

Run the following commands from the solution root for Infrastructure's SQL Server context.

```text
BudgetManager.Infrastructure.Persistence.ApplicationDbContext
```

## Add a migration

```powershell
dotnet ef migrations add <MigrationName> `
    --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext `
    --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --output-dir Persistence\Migrations
```

```powershell
dotnet ef migrations add <MigrationName> --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --output-dir Persistence\Migrations
```

## Remove the latest migration

```powershell
dotnet ef migrations remove `
    --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext `
    --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```

```powershell
dotnet ef migrations remove --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```

## Update the development database

```powershell
dotnet ef database update `
    --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext `
    --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj `
    --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```

```powershell
dotnet ef database update --context BudgetManager.Infrastructure.Persistence.ApplicationDbContext --project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj --startup-project .\src\BudgetManager.Infrastructure\BudgetManager.Infrastructure.csproj
```

Use `database update` on development workstations. The production migration strategy remains to be defined alongside the presentation layer and deployment process.

## Special indexes in the initial migration

With EF Core 10, add unique indexes on the `Iban` and `Bic` complex type values manually in the initial migration. It must include the following code.

```csharp
migrationBuilder.CreateIndex(
    name: "IX_Accounts_Iban",
    table: "Accounts",
    column: "Iban",
    unique: true);

migrationBuilder.CreateIndex(
    name: "IX_Banks_Bic",
    table: "Banks",
    column: "Bic",
    unique: true);
```

Keep these additions until the EF Core model represents the indexes directly.

# User seeding

Use this configuration structure for seeding.

```json
{
  "Seed": {
    "Users": {
      "Enabled": true,
      "Users": {
        "<UserCode>": {
          "Enabled": true,
          "Role": "Administrator",
          "Email": "admin@budgetmanager.local",
          "LastName": "Administrator",
          "FirstName": "Bootstrap"
        }
      }
    }
  }
}
```

See [Infrastructure](infrastructure.md) for configuration details and seeding behavior.

## Development password

Never put the password in version-controlled configuration. User Secrets belong to `BudgetManager.Web`, the startup project and composition root.

Initialize User Secrets once from the solution root.

```powershell
dotnet user-secrets init --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Set or replace a seeded user's password.

```powershell
dotnet user-secrets set "Seed:Users:Users:<UserCode>:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

For `BootstrapAdmin`, use the following command.

```powershell
dotnet user-secrets set "Seed:Users:Users:BootstrapAdmin:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

List configured secrets locally.

```powershell
dotnet user-secrets list --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

PowerShell requires no escaping of the `:` separators in the key.

## Production password

Use the deployment environment's secret management mechanism. The following example uses a Docker environment variable.

```yaml
environment:
  Seed__Users__Enabled: "true"
  Seed__Users__Users__BootstrapAdmin__Password: "${BOOTSTRAP_USER_PASSWORD}"
```

The environment's secret manager must supply `BOOTSTRAP_USER_PASSWORD` itself.
