<p align="right">
  🌐 <strong>English</strong> | <a href="README.fr.md">Français</a>
</p>

# BudgetManager.Web.JsTests

[← Back to README](../../README.md)

---

Unit tests for the JavaScript code in `BudgetManager.Web`.

## Prerequisites

- Node.js
- npm

## Installation

```bat
cd tests\BudgetManager.Web.JsTests
npm ci
```

## Running tests

```bat
npm test
```

For interactive watch mode, run the following command.

```bat
npm run test:watch
```

To include JavaScript coverage, run the coverage script.

```bat
npm run test:coverage
```

Tests load production scripts from `src/BudgetManager.Web/wwwroot/js` using Vite's `import.meta.glob`. Because these files live outside the test project root, `vitest.config.mjs` enables `coverage.allowExternal` so Vitest/V8 can collect coverage. The configuration resolves `coverage.include` to a normalized absolute path relative to `vitest.config.mjs` to match the executed files unambiguously. Tests contain no copies of production code.

## Solution integration

`BudgetManager.sln` lists the test directory under the `tests` solution folder so the files are accessible in Visual Studio.

`tools\test_solution.bat` runs these tests with coverage after the .NET tests.

## GitHub Actions

The `.github/workflows/ci.yml` workflow installs Node.js LTS, runs `npm ci` followed by `npm run test:coverage` and publishes the report as the `javascript-coverage` artifact.

## Running from the repository root

Run just this suite with coverage to skip longer suites such as `BudgetManager.Infrastructure.Tests`.

```bat
tools\test_solution.bat --js
```

By default, `tools\test_solution.bat --js` opens `coverage\index.html` after a successful run. Add `--no-open` to suppress this behavior.

Test output is summarized by default. Add `--verbose` to show the full Vitest
output; if the test command fails, its full logs are printed automatically.

> **Vitest 5 configuration** uses explicit ESM (`.mjs`). Coverage settings belong under `test.coverage` in `vitest.config.mjs`.

Vitest enforces a minimum of `0.01` for statements, branches, functions and lines. This catches runs that cover no production code without setting a substantive coverage target yet.

## Coverage scope

The suite covers application scripts under `wwwroot/js`, including `budget-actions.js`, `budget-sharing.js`, `budget-ownership-transfer.js`, `sidebar.js`, `site.js`, `entity-manager.js` and the Bank, BudgetCategory, Account and User managers. Tests load jQuery 3.8.0, matching `src/BudgetManager.Web/libman.json`. They selectively mock third-party components outside the test scope, including DataTables, Bootstrap Multiselect and Bootstrap modals.

Tests exercise manager and sidebar behavior, including errors, validation, confirmations, system preferences and keyboard shortcuts. They also check scrollbar changes and fixed-header table positioning. Tests execute the global `site.js` helpers `textToHtml`, `validateForm` and `applyMultiSelectWidth` through exports added by the `expose-site-utilities-for-tests` Vite plugin without copying production code.
