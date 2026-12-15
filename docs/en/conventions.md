<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/conventions.md">Français</a>
</p>

# Development conventions

[← Back to README](../../README.md)

---

These conventions keep the codebase consistent, readable and easy to maintain.

# General principles

Keep solutions simple, write explicit code, limit side effects, keep business rules in the domain and avoid premature optimization.

# Project structure

The solution follows Clean Architecture.

```
src
├── BudgetManager.Domain
├── BudgetManager.Application
├── BudgetManager.Infrastructure
└── BudgetManager.Web

tests
├── BudgetManager.Domain.Tests
├── BudgetManager.Application.Tests
├── BudgetManager.Infrastructure.Tests
├── BudgetManager.Web.Tests
└── BudgetManager.Web.JsTests
```

Each project has a single responsibility. `BudgetManager.Web.JsTests` is an npm suite represented by a solution folder. The other four test projects are .NET projects.

# Feature structure

Group use cases by feature, as in the Budget example below.

```
Budget
├── Create
├── Update
├── Delete
├── GetById
├── Search
└── Common
```

A use case folder usually contains a command or query, its handler, a validator if needed and any DTOs specific to the use case.

# Class layout

Declare members in this order.

1. Primary constructor
2. Constants
3. Private fields
4. Public properties
5. Explicit constructor
6. Private methods
7. Protected methods
8. Public methods

# Constructors

Prefer primary constructors when they improve readability.

```csharp
internal sealed class BudgetContext(
    IBudgetRepository budgetRepository,
    EntityCacheContext cache,
    ICurrentUser currentUser) : IBudgetContext
```

# Naming

Choose descriptive names.

```text
currentUserId
transferAccountId
budgetCategory
```

Avoid vague names and abbreviations that obscure meaning.

```text
id
item
obj
tmp
```

Short names like `id` or `item` are acceptable in a narrow scope where their meaning is obvious. Otherwise, prefer a specific business term.

# Methods

Give each method one purpose. Prefer short methods and extract private methods only when they make the code easier to read.

# Exceptions

Reserve exceptions for business rule violations and unexpected technical failures. Never use them for normal control flow.

# Domain

The domain is the single source of truth for business rules. Validators cannot replace business invariants.

# Application

Handlers orchestrate use cases by loading aggregates, calling domain methods and requesting persistence. Keep business logic out of handlers.

# Validators

Validate input, preconditions and conditions requiring persistence access. Never change system state during validation. Use `DependentRules` when a prior result can save unnecessary checks.

# Contexts

Use contexts to load aggregates once, share instances throughout the current scope and centralize simple checks. Boolean methods must never throw when a resource is missing.

# Repositories

Use repositories only for commands and query services for reads. `GetTrackedByIdAsync()` methods must return complete aggregates when found.

# Query Services

Return DTOs, use `AsNoTracking()` and never expose domain entities.

# Entity Framework Core

Keep all mapping outside entities using `IEntityTypeConfiguration<T>`. Leave entities free of Entity Framework attributes.

# Nullability

Nullable reference types are enabled. Prefer `required` when it improves safety. Use the null-forgiving operator `!` sparingly.

# Comments

Write code that readers can understand on its own. Reserve XML comments for public interfaces, non-obvious behavior and special business rules. Explain *why* a decision was made and avoid restating *how* the code works.

# Tests

Follow Arrange, Act, Assert. Test one intent at a time. Use this naming pattern.

```
Method_Condition_ExpectedResult
```

For example, the following test describes an ownership transfer.

```
TransferOwnership_WhenCurrentUserIsNotOwner_Throws
```

# CancellationToken

Always use the current test's cancellation token.

```csharp
TestContext.Current.CancellationToken
```

Handlers, repositories and query services always propagate the `CancellationToken`.

# Mocks

Unit tests run without a database and use NSubstitute when needed. Infrastructure integration tests start SQL Server through Testcontainers. See the [Docker prerequisites](testing.md#docker-prerequisites).

# Formatting

Use whitespace generously and split method calls across lines when it helps readability.

```csharp
await repository.UpdateAsync(
    budget,
    cancellationToken);
```

Readability takes precedence over line count.

# Philosophy

Favor simplicity, readability, clear responsibilities, a rich domain and an architecture that is easy to test. Prefer explicit code even when it takes more lines. Adopt a convention only if it improves readability, consistency or maintainability over time.

# Resources and streams

When an Application model carries a `Stream`, the public contract must specify ownership. For email attachments and inline images, the caller owns the streams, keeps them open until `SendAsync` completes and disposes of them afterwards. The email service never disposes of supplied streams.

The XML comments on the relevant abstractions document this rule.
