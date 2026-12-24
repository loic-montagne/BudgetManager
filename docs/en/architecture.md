<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/architecture.md">Français</a>
</p>

# Architecture

[← Back to README](../../README.md)

---

## Overview

BudgetManager uses Clean Architecture to separate the business domain, use cases, technical infrastructure and presentation. Each layer has a single responsibility and depends only on the layers below it.

```
                 Web
              ┌───┴───┐
              ▼       ▼
        Application  Infrastructure
              │       │
              └───┬───┘
                  ▼
                Domain


Web ───────────────► Application
Web ───────────────► Infrastructure
Infrastructure ────► Application
Infrastructure ────► Domain
Application ───────► Domain
```

The domain is independent of the technology stack.

---

# Solution layout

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

`BudgetManager.Web.JsTests` is an npm suite represented by a solution folder. The other four test projects are .NET projects.

---

# Domain

The Domain project contains business logic exclusively. It defines aggregates, entities, value objects, enumerations and business exceptions. It enforces all business rules and invariants without dependencies on frameworks such as Entity Framework, MediatR or ASP.NET Core.

---

# Application

The Application project groups use cases by feature. A typical feature looks like this.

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

---

# Validation

Validation takes place at two levels.

## FluentValidation

Validators check data formats, conditions that require access to persistent data and use case preconditions. Business rules still apply independently.

## Domain

The domain enforces all invariants, business rules and business permissions. It stays consistent even if a validator misses a rule.

---

# Contexts

Validators and handlers use contexts to load aggregates, cache them within the current scope and run simple business queries. This avoids repeated loads and duplicate repository access code.

Each context loads entities tracked by Entity Framework. A given entity is loaded only once during a use case.

---

# Repositories

Only commands use repositories. Repositories work with domain aggregates or save personal settings such as followed budgets and the home page layout. The `GetTrackedByIdAsync()` methods always return a complete aggregate when found.

---

# Query Services

Query services project data directly into DTOs without loading aggregates. This keeps reads efficient, avoids unnecessary tracking and preserves domain independence.

---

# MediatR behaviors

## AuthorizationBehavior

Checks that the current user is authenticated.

## ValidationBehavior

Runs all validators before the handler. Validators run sequentially to prevent concurrent access to the same DbContext.

---

# Error handling

The domain throws exceptions when a change would violate an invariant or business rule.

Application exceptions also represent missing resources, invalid requests, unauthenticated users and forbidden access. The presentation layer translates these errors into responses appropriate to the protocol.

---

# Concurrency

The persistence layer uses optimistic concurrency (RowVersion). Validators cannot rule out concurrent changes. The domain checks invariants on every mutation.

---

# External services and email

External services follow the dependency inversion principle. Email illustrates how the layers interact.

```text
Application
    IEmailSender
    IEmailTemplateRenderer
    ITemplatedEmailSender
          ▲
          │ implementations
          │
Infrastructure
    SmtpEmailSender
    EmailTemplateRenderer
    TemplatedEmailSender
          ▲
          │ direct use
          │
Web / custom Identity pages
    ITemplatedEmailSender
```

Application owns the email models and keeps them independent of SMTP, MailKit and MimeKit.

Custom Identity pages call `ITemplatedEmailSender` directly instead of using `Microsoft.AspNetCore.Identity.UI.Services.IEmailSender`. This gives them access to Budget Manager's localized templates and subject lines.

---

# Tests

Tests are organized by layer.

## Domain

Domain tests cover business rules, invariants and value objects.

## Application

Application tests cover handlers, validators, behaviors, contexts and architectural conventions to catch functional regressions early.

---

# Design principles

- Clean Architecture
- Domain-Driven Design
- CQRS
- Repository Pattern
- Dependency Injection
- Validation Behavior
- Optimistic Concurrency
- Aggregate Root
