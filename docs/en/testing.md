<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/testing.md">Français</a>
</p>

# Testing

[← Back to README](../../README.md)

---

## Purpose

Tests should catch functional regressions quickly, stay readable and maintainable and avoid unnecessary dependencies on implementation details. Aim to cover meaningful business behavior. Chasing 100% code coverage can encourage artificial tests.

# Organization

Each test project focuses on one layer.

```
tests
├── BudgetManager.Domain.Tests
├── BudgetManager.Application.Tests
├── BudgetManager.Infrastructure.Tests
├── BudgetManager.Web.Tests
└── BudgetManager.Web.JsTests
```

`BudgetManager.Web.Tests` contains focused unit tests for the ASP.NET Core presentation layer.

## Test platform

The solution selects Microsoft.Testing.Platform as its .NET test runner in the root `global.json`. Tests use xUnit v3. `coverlet.MTP` collects code coverage and supports Cobertura output. The xUnit integration with Microsoft.Testing.Platform produces TRX results.

## Mutation testing with Stryker.NET

[Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) temporarily modifies the selected layer's compiled code and checks whether tests detect the changes. For example, changing `>` to `>=` in a length check should fail the test that accepts the maximum length.

Run mutation analysis separately from Coverlet coverage at the repository root.

```bat
tools\mutation_test_solution.bat --domain
tools\mutation_test_solution.bat --application
tools\mutation_test_solution.bat --infrastructure
tools\mutation_test_solution.bat --web
```

Each command uses only the selected layer's tests.

| Option | Target project | Test configuration |
| --- | --- | --- |
| `--domain` | `BudgetManager.Domain.csproj` | [BudgetManager.Domain.Tests](../../tests/BudgetManager.Domain.Tests/stryker-config.json) |
| `--application` | `BudgetManager.Application.csproj` | [BudgetManager.Application.Tests](../../tests/BudgetManager.Application.Tests/stryker-config.json) |
| `--infrastructure` | `BudgetManager.Infrastructure.csproj` | [Stryker configuration](../../src/BudgetManager.Infrastructure/stryker-config.json) and [BudgetManager.Infrastructure.Tests fast mode](../../tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj) |
| `--web` | `BudgetManager.Web.csproj` | [BudgetManager.Web.Tests](../../tests/BudgetManager.Web.Tests/stryker-config.json) |

Configurations use the `mtp` runner for xUnit v3, a [preview feature](https://stryker-mutator.io/docs/stryker-net/configuration/#test-runner-string) in the installed version. For Infrastructure, both the local script and GitHub Actions set `InfrastructureMutationTests=true` in Stryker's environment. MSBuild builds `BudgetManager.Infrastructure.Tests` in fast mode, excluding SQL Server and Web scenarios and their dependencies. Build outputs and restore files are isolated in `bin/mutation` and `obj/mutation`.

Run the same selection directly without Stryker as follows.

```powershell
dotnet test --project tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj -p:InfrastructureMutationTests=true
```

Stryker analyzes all Infrastructure code with only the fast tests. Mutations reached exclusively by SQL tests can appear as `NoCoverage`. The score measures how well fast tests detect mutations across the entire layer.

Fast tests inspect EF Core migration operations in memory, including schema constraints, manually added indexes and category association transfers. SQL integration tests verify execution against a real database.

Fast mode also compares the relational model with the latest EF Core snapshot in memory to detect schema changes requiring a migration.

Pagination tests intercept generated SQL commands and supply simulated results without opening a connection. Generic repository tests inspect EF Core entity tracking by intercepting saves before writes.

The Web analysis runs `BudgetManager.Web.Tests` without Docker or SQL Server. GitHub Actions enforces a 95% mutation score for the Web C# project. The JavaScript suite runs separately with Vitest.

Review mutations by file and line in the relevant HTML report.

- `mutation_results/domain/reports/mutation-report.html`
- `mutation_results/application/reports/mutation-report.html`
- `mutation_results/infrastructure/reports/mutation-report.html`
- `mutation_results/web/reports/mutation-report.html`

Use `mutation-report.json` for scripted analysis. `test_solution.bat` preserves reports. To compare runs, save copies before rerunning Stryker.NET or running [`clean_solution.bat`](tools.md#clean_solutionbat).

- **Killed** means at least one test detected the change.
- **Survived** means tests still passed. Check whether the mutation affects expected behavior before adding a test.
- **NoCoverage** means the selected tests never reached the mutation.
- **Timeout** counts as a detection. Review these cases separately.

The [mutation score](https://stryker-mutator.io/docs/mutation-testing-elements/mutant-states-and-metrics/) includes uncovered mutations in the denominator and excludes ignored mutations and those that fail to compile. Local runs also enforce a blocking threshold of 95% for each layer. See [script options](tools.md#mutation_test_solutionbat).

### Stryker.NET in GitHub Actions

The [Mutation tests](../../.github/workflows/mutation-tests.yml) workflow always analyzes Domain, Application, Infrastructure and Web for pull requests targeting `main`. Once the workflow is on the default branch, open **Actions → Mutation tests → Run workflow**, select a branch and confirm to start a manual run.

On each push to `main`, the `cadence` job reads GitHub Actions run history. The [counting script](../../.github/scripts/mutation-cadence.sh) runs an initial baseline analysis, then waits for at least five new commits since the last automatic analysis on that branch. Manual runs, pull requests and skipped jobs leave the count unchanged. A failed analysis counts as a run.

The count includes commits introduced by merges. If a push takes the count from four to seven, Stryker analyzes the last commit once and starts counting again from there. If no recent baseline is available, the workflow runs the analyses again. Regular CI still runs on every push to `main`.

The four layers run in parallel on Ubuntu runners. Each job restores the manifest version of Stryker.NET and fails if the initial tests fail or the mutation score falls below **95%**. Infrastructure runs fast tests without a SQL service, using two workers and a 20-minute limit. Web runs the Web .NET suite with its in-memory test server.

Open **Artifacts** in the run summary and download `mutation-Domain`, `mutation-Application`, `mutation-Infrastructure` or `mutation-Web`. HTML and JSON reports remain available for 14 days even if a score falls below the threshold. If analysis stops before producing a report, the upload step flags the missing report.

To block merges on failure, make `Stryker.NET (Domain)`, `Stryker.NET (Application)`, `Stryker.NET (Infrastructure)` and `Stryker.NET (Web)` required checks in the protection rules for `main`.

# Philosophy

Each test should verify and document one expected behavior, be easy to understand and run independently. Prefer some duplication when excessive abstraction would obscure intent.

# Test structure

Follow Arrange, Act, Assert.

```csharp
// Arrange

...

// Act

...

// Assert

...
```

Use this naming convention.

```
Method_Condition_ExpectedResult
```

Here is an example.

```
TransferOwnership_WhenCurrentUserIsNotOwner_Throws
```

# Domain tests

Domain tests cover business invariants, rules, methods, value objects and business exceptions without infrastructure dependencies.

# Application tests

Application tests cover handlers, validators, behaviors, contexts, architectural conventions and user lifecycle workflows, including temporary password generation, activation and sending activation emails.

`CreateUserCommand` no longer takes or validates a password. Creation tests verify that the handler requests a 20-character temporary password from `IPasswordGenerator`, passes it to `IUserManager`, dispatches `SendUserActivationEmailCommand` and returns the account ID and link expiration date. Activation tests cover the user-selected password policy where it applies.

Tests focus on component interactions, repository and query service calls, `CancellationToken` propagation and expected use case behavior.

# Infrastructure tests

Infrastructure combines unit tests for technical components with integration tests against real SQL Server instances started through Testcontainers. Each integration test uses an isolated database.

Coverage includes the following areas.

- Applying migrations, EF Core mapping, SQL Server constraints and indexes
- Transactional Identity operations including activation and temporary password replacement
- Full activation rollback for invalid tokens or passwords and preservation of pending activation details
- Token providers and lifetimes, temporary password generation under Identity policy
- Conversion to the configured time zone, including daylight saving transitions
- Optimistic concurrency through `RowVersion`
- Repositories, query services and SQL translation
- Pagination, sorting, search and complex types `Iban` and `Bic`
- Auditing, initialization and Identity seeding

## Docker prerequisites

By default, `BudgetManager.Infrastructure.Tests` starts SQL Server with Testcontainers and requires a Docker engine. Set `BUDGETMANAGER_SQLSERVER_CONNECTION` to target an existing SQL Server instance.

On Windows, we recommend Docker Desktop with the WSL 2 backend.

### Windows installation

Check whether WSL is available.

```powershell
wsl --version
```

If WSL is missing, open PowerShell as administrator and run the following command.

```powershell
wsl --install
```

Restart Windows if prompted. For an existing installation, update WSL and set WSL 2 as the default.

```powershell
wsl --update
wsl --set-default-version 2
```

Install Docker Desktop for Windows with the WSL 2 backend and start Docker Desktop.

### Verification

Check that the Docker client and server are accessible.

```powershell
docker version
```

Verify that a container can run.

```powershell
docker run --rm hello-world
```

Run Infrastructure tests from the solution root.

```powershell
dotnet test tests/BudgetManager.Infrastructure.Tests
```

You can also use Visual Studio Test Explorer with Docker Desktop running in the background. Testcontainers automatically starts SQL Server so you can skip local SQL Server installation. The first run may take longer if Docker needs to download the image.

`BudgetManager.Domain.Tests` and `BudgetManager.Application.Tests` run without Docker.

# Test doubles

Use NSubstitute when a unit test can run without the actual dependency. Domain and Application tests run without a database.

Infrastructure integration tests use SQL Server for behavior that depends on the relational engine. Fast tests can check EF Core translation by inspecting generated SQL before execution.

# CancellationToken

Use the current test's token to reproduce real use case behavior.

```csharp
TestContext.Current.CancellationToken
```

# Readability

Choose explicit variable names and split method calls across lines when that improves clarity.

# Regression tests

When possible, reproduce a bug in a test before fixing it. Place the test in the layer responsible for the rule.

- Application covers orchestration, validation and interactions between abstractions.
- Infrastructure covers Identity, EF Core, SQL Server, configuration and real transactions.
- Domain covers infrastructure-independent business invariants.

Adapt or remove tests for discontinued behavior even if that lowers test counts or coverage. When validators both check an ID and load a user, include empty and unknown IDs to ensure validation returns an error without a secondary exception.

# Web tests

`BudgetManager.Web.Tests` covers presentation-specific C# behavior without duplicating checks in Domain, Application and Infrastructure.

- Modern DataTables protocol accepted by `DataTablesModelBinder`
- Web extensions, culture cookies and current user mapping from HTTP claims
- Web models and significant binding contracts
- Business error localization and `RequiredLabelTagHelper`
- MVC controller results, parameters forwarded to MediatR and the DataTables JSON contract
- Identity Razor PageModel conventions and simple behaviors
- ASP.NET Core startup and HTTP middleware using the real `Program.cs` on an in-memory server

The startup tests replace the EF Core migrator and seeders and reject database connections. They run in the same Docker-free Web suite. Web tests also check the rendered output of selected Razor views. `BudgetManager.Web.JsTests` covers application JavaScript, and Playwright scenarios exercise the interface in Chromium.

## JavaScript tests

[JavaScript unit tests](../../tests/BudgetManager.Web.JsTests/README.md) in `tests/BudgetManager.Web.JsTests` use Vitest with jsdom. Vite loads production scripts as modules from `src/BudgetManager.Web/wwwroot/js` without copying application code. Vitest/V8 can then instrument the actual files and measure coverage.

Install dependencies.

```bat
cd tests\BudgetManager.Web.JsTests
npm ci
```

Run tests.

```bat
npm test
```

Run with JavaScript coverage.

```bat
npm run test:coverage
```

The suite covers `phone-number.js`, `password-requirements.js`, `password-visibility.js`, `user-profile-menu.js`, `manage-profile.js` and scripts coupled to jQuery or DataTables, including `sidebar.js`, `entity-manager.js` and entity managers.

### Running the full suite

`tools\test_solution.bat` also restores npm dependencies with `npm ci`, runs `npm run test:coverage` and writes the JavaScript HTML report here.

```text
tests\BudgetManager.Web.JsTests\coverage\index.html
```

ReportGenerator consolidates .NET coverage separately from Vitest/V8. `test_solution.bat` checks that the Vitest summary contains instrumented lines so instrumentation failures cannot pass as valid zero-coverage runs.

The console shows a summary by default. Use `--verbose` to display full test
logs, including Docker and SQL Server output. If a test command fails,
`test_solution.bat` prints that command's full logs automatically.

## Browser workflows

Playwright uses real ASP.NET Core startup, LibMan assets and the isolated Infrastructure SQL Server database. Chromium checks account filtering by bank, IBAN sorting, pagination, category association and correction of a duplicate budget name. CI restores LibMan and installs Chromium before enabling these scenarios.

The budget scenarios also cover category removal, transaction creation and editing with external accounts, read-only details and confirmed deletion, and reordering categories and transactions by pointer, simulated touch and keyboard. Query and HTTP tests check bank operation grouping and verify that the section is hidden on an empty budget.

On Windows, run from the repository root with Docker running.

```bat
tools\test_solution.bat --with-browser --no-open
```

To run only Infrastructure's Web tests without generating the consolidated report, use these commands.

```powershell
Push-Location src/BudgetManager.Web
libman restore
Pop-Location
dotnet build tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj
powershell -NoProfile -File tests/BudgetManager.Infrastructure.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
$env:BUDGETMANAGER_BROWSER_TESTS = '1'
dotnet test --project tests/BudgetManager.Infrastructure.Tests/BudgetManager.Infrastructure.Tests.csproj --no-build -- --filter-namespace 'BudgetManager.Infrastructure.Tests.Web'
```

## Budget HTTP contracts

Infrastructure tests exercise budget creation and management, antiforgery protection and HTML encoding against the ASP.NET Core application and a test SQL Server database. The test harness supplies the request identity for these scenarios. Identity workflows cover password sign-in, rejection of expired reset links, account activation, sign-in with a single-use recovery code and updating the profile picture.

HTTP checks also verify budget privacy on full and partial views and administrator-only access to account listing and closure. Antiforgery cases cover bank creation, account closure, category deletion and activation email resending. A Chromium workflow creates a bank and closes an account through modals.
