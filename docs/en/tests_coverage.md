<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/tests_coverage.md">Français</a>
</p>

# Test coverage

[← Back to README](../../README.md)

---

This page summarizes the behavior currently exercised by the test suite. For quantitative code coverage, use the generated reports.

# Domain layer

Domain tests guard against regressions in business rules. They cover factory methods, entities, value objects, enumerations, permissions, business methods, aggregate invariants, authorization rules and error scenarios.

# Application layer

## Handlers

Tests exercise command and query handlers on successful and failing paths. They check aggregate loading and mutation, repository and query service calls, context interactions and `CancellationToken` propagation.

## Validators

Tests cover syntax and business checks, dependent rules (`DependentRules`), context interactions and valid inputs.

## Behaviors

MediatR behavior tests cover authorization, validation, validator execution order, aggregation of validation errors and `CancellationToken` propagation.

## Contexts

Tests check aggregate loading, scoped caching, verification methods, missing resources and business states such as editability, locking and unlocking.

## Architecture

Architecture tests check for a handler per request, validator registration and compliance with architectural conventions.

# Infrastructure layer

Infrastructure tests cover technical behavior and SQL Server interactions.

## Model and migrations

- Applying the initial migration
- `Iban` and `Bic` complex types and `UDecimal` precision
- `RowVersion` concurrency tokens
- Relationship delete behavior
- The filtered index enforcing a single owner per budget
- Manually added SQL Server unique indexes for IBAN and BIC

## Persistence and concurrency

- Auditing on creation and modification, including when there is no current user
- Translating `DbUpdateException` to `UpdateException` and `DbUpdateConcurrencyException` to `ConcurrencyException`
- Detecting concurrent writes

## Repositories

- Creation, updates and deletion
- Uniqueness and usage checks, including case- and accent-insensitive collation
- Tracked loading in the `Account`, `Bank`, `BudgetCategory`, `Budget` and `Transaction` repositories
- Loading associated budgets when tracking a category
- Loading the entire `Budget` aggregate
- Marking the budget root as modified when a child changes
- Deleting a complete `Budget` aggregate and cascading to access records and transactions while preserving referenced external entities
- Preventing deletion of a user still referenced by a `BudgetAccess`

## Query Services

Tests execute queries against SQL Server to verify actual translation. They cover projections, complex types, bitwise permissions, signed amounts, budget aggregations, `LIKE` searches and special character escaping, filters, pagination, sorting, user access and roles.

## Initialization and seeding

Tests check seeder order, role creation, creation of multiple configured users, idempotency, role assignment to existing users, global and per-user disabling and configuration validation.

# Web layer

Web tests cover C# presentation behavior.

- Modern DataTables binding (`draw`, `search[value]`, `start`, `length` and multiple sort criteria), response structure and criteria mapping on covered endpoints
- Presentation extensions and the culture cookie
- Current user and HTTP claims
- Form models and significant binding metadata
- Business error localization and the required field TagHelper
- MVC controller results and guard clauses
- Mapping create, edit, delete and close commands in business controllers
- Mapping Bank, BudgetCategory and Account edit models, including audit data and related lists
- Shared command handling by `SenderController` for success, validation errors, Application errors and unhandled errors
- Identity page validation and navigation conventions

These tests avoid duplicating Application business rules. A separate Vitest/jsdom suite covers application JavaScript without fully rendering Razor and CSS in a browser.

# Limitations

C# Web tests focus on presentation. Infrastructure tests also cover selected [browser workflows](testing.md#browser-workflows) and [HTTP contracts](testing.md#budget-http-contracts).

# Maintaining coverage

Add tests with each new feature to reduce the risk of regressions as the project evolves.

## Additional regression coverage

Targeted scenarios address gaps identified during code reviews.

- Each `ErrorCode` used by an Application validator appears in at least one test.
- Transaction creation and updates check account existence and state, category association, name uniqueness and transfer accounts.
- Tracked repositories handle missing entities.
- Uniqueness checks on key entities exercise `excludingId`.
- An account used solely as a transfer destination still counts as in use.
- Chromium tests cover batch sharing, reopening the transfer dialog, email lookup and recipient confirmation. They check the saved access rights in SQL Server.
- HTTP tests check that the server rejects forged permissions and transfers submitted against a stale budget version.
- SQL Server ownership transfers to existing members and new users preserve exactly one owner.
- Tests exercise `TransferOwnershipAsync` separately from `UpdateAsync`, including detached aggregates, incorrect previous owners and save failures.
- A failed second persistence step rolls back the transaction and leaves the original owner in place.
- Generic budget update tests isolate ordinary mutations from ownership transfer logic.
- After transfer to an existing member, reloading from SQL Server verifies the new owner's implicit permissions and the former owner's retained full permissions.
- Untracked dependents exercise `Restrict` and `Cascade` in SQL Server independently of the `ChangeTracker`.
- Whitespace-only searches behave like an omitted search.
- Full user reads work for users without roles.
- Combinations of invalid identifiers exercise conditional validation rules and ensure no exception escapes FluentValidation.
- All search validators reject unknown sort fields and directions.
- Separate transaction update cases cover required names, amounts, methods, transfer accounts and budget membership.
- Tests assert the literal values of key contractual `ErrorCodes` and IBAN/BIC validator codes.
- Direct tests cover internal budget ownership guards (`UserIsNotOwner`, owner promotion and demotion).
- EF model checks cover collations on searchable text columns, including `Iban`, `Bic`, users and roles.
- SQL Server tests exercise unique indexes with differences in case or accents alone and verify actual IBAN and BIC uniqueness.
- All four main `Restrict` relationships use untracked dependents to verify that SQL Server rejects deletions.
- SQL searches check literal escaping of `_`, `[` and `\`, case- and accent-insensitive comparisons and multi-term `OR` semantics.
- Seeding tests exercise role creation and assignment failures.

## Additional branch coverage

The suite directly exercises branches previously reached only indirectly.

- `AccountContext.IsOpenedAsync` and `IsClosedAsync` for a missing account
- Both associated and unassociated categories for a budget
- Independent budget and category matches in `TransactionContext`
- Each `Iban` and `Bic` value object error class and its exact code
- `UDecimal` arithmetic limits including `decimal` overflow
- Concurrent ownership transfers where a stale context must never overwrite a committed transfer

These transitions can easily regress during refactoring even when overall functional coverage is high.

## User management

Application tests cover the following cases.

- Email address and phone number normalization
- Required profile fields and maximum lengths
- Optional, valid, invalid and overly long phone numbers
- Identity validation of the new password during activation and reporting multiple errors
- Required roles, case-insensitive duplicates, roles unknown to the application and roles missing from Identity
- User existence for profile updates and email changes
- Preventing changes to another user's profile or email and preventing replacement or deletion of another user's profile picture
- Blocking email changes while the current address remains unconfirmed
- Checking the old address before generating a change token
- New address uniqueness excluding the current user
- Token and address validation when confirming an email change
- Preference validation during profile updates
- Preventing deletion of the current user or a budget owner
- Authorization roles required by each command
- Exact command mapping to `UserProfileData` and calls to `IUserManager`
- Generation of a 20-character temporary password at creation, activation email dispatch and return of the expiration date
- Activation token validity, unconfirmed account state and matching password confirmation
- Empty or unknown activation user IDs return validation errors without secondary exceptions. Password policy checks run only after resolving the user.
- Validation of the activation page name, subject and strictly positive token lifetime
- Activation emails with a URL from `IActivationUrlGenerator`, expiration calculated in UTC and a date displayed in the configured time zone
- URL generation failures prevent sending and recording activation dates. Delivery failures also prevent recording dates.

Infrastructure tests exercise SQL Server and ASP.NET Core Identity directly.

- User, email and role existence checks
- Activation link generation preserving route values and replacing any caller-supplied `activationCode` with a valid Identity token
- Budget owner detection
- Complete user creation with multiple roles and rollback on password or role assignment failure
- Profile, phone and role updates
- Self-service profile updates preserving email and roles
- Case-insensitive role comparison
- Rollback if role management fails after saving the profile
- Generating an email change token without immediately modifying the user
- Atomic confirmation of changes to `Email` and `UserName` and rollback for invalid tokens or failed username updates
- Rollback when profile persistence fails after a phone change
- Atomic deletion of a user and their non-owner access records, with rollback if owner access prevents Identity deletion
- Actual Identity password policy and generation of compliant temporary passwords
- Atomic activation covering email confirmation, temporary password replacement and clearing activation dates
- Activation rollback for an invalid token or new password
- Separate `AccountActivation`, `EmailChange` and `PasswordReset` providers with lifetimes of seven days, 24 hours and one hour respectively
- Token lifetime and time zone configuration validation
- `Europe/Paris` conversion in winter and summer
- Registration of Identity abstractions in dependency injection

## Length boundaries and user characters

Tests exercise `MaximumLength` boundaries. Each required text field accepts exactly its maximum length and rejects `max + 1` with the expected error code. Boundary cases include `Email`, `FirstName`, `LastName` and `PhoneNumber`.

Email addresses containing characters incompatible with Identity's `UserName` are rejected. Explicitly allowed characters (`.`, `_`, `-`, `+`) remain valid.

Asynchronous tests use `TestContext.Current.CancellationToken` to follow the xUnit lifecycle and support cancellation.

## Web JavaScript tests

`BudgetManager.Web.JsTests` covers application scripts under `wwwroot/js`.

- Profile, password and phone scripts
- `sidebar.js`, `site.js`, `budget-actions.js`, `budget-sharing.js` and `budget-ownership-transfer.js`
- `entity-manager.js`
- Bank, BudgetCategory, Account and User managers

Tests for scripts tightly coupled to jQuery use real jQuery 3.8.0. Selective mocks of DataTables, Bootstrap Multiselect and Bootstrap modals let tests check interactions, column rendering, filters, confirmations, preferences and key AJAX workflows independently of third-party internals.

Vitest runs with jsdom. Vite loads production scripts from `src/BudgetManager.Web/wwwroot/js` so V8 instruments the executed files.

`npm run test:coverage` produces JavaScript coverage separately from .NET coverage. Vitest checks that coverage is nonempty. GitHub Actions runs the same command on pushes to `main` or `master` and on pull requests, saving the report as `javascript-coverage`.

### JavaScript source paths

`vitest.config.mjs` lives in `tests/BudgetManager.Web.JsTests`, while production scripts live in `src/BudgetManager.Web/wwwroot/js`. The configuration builds a normalized absolute coverage pattern.

```javascript
const productionJavaScript = path
    .resolve(projectDirectory, '../../src/BudgetManager.Web/wwwroot/js/**/*.js')
    .replaceAll('\\', '/');
```

`coverage.allowExternal: true` enables collection outside the Vitest root. `coverage.include: [productionJavaScript]` matches the absolute paths of the executed modules.

Vitest enforces minimum thresholds of `0.01` for statements, branches, functions and lines to fail runs that cover no production code. These thresholds serve as an instrumentation check.

Scenarios cover generic and specialized managers, the sidebar and `site.js`, including AJAX success and failure, validation, confirmations, keyboard input, system preferences, scrollbar changes and fixed header positioning. Tests exercise the global `site.js` helpers `textToHtml`, `validateForm` and `applyMultiSelectWidth` directly through exports added by the `expose-site-utilities-for-tests` Vite plugin.
