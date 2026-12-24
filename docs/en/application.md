<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/application.md">Français</a>
</p>

# Application

[← Back to README](../../README.md)

---

## Purpose

`BudgetManager.Application` implements use cases and coordinates the domain, persistence and external services. Aggregate invariants belong to Domain. Application coordinates rules spanning multiple aggregates or requiring persistence access without duplicating entity behavior.

# Organization

Features are grouped by business area. The following example illustrates the Budget feature.

```
Budget
├── Create
├── Update
├── Delete
├── GetById
├── Search
├── ReorderCategories
└── Common
```

A use case folder typically contains a command or query, its handler, a validator when needed and any use case-specific DTOs.

# CQRS

Commands handle writes. Queries read DTOs directly through query services without loading aggregates.

# Validation

FluentValidation validators check input, preconditions and rules that require reading persisted data. Domain rules still apply independently.

# Contexts

Contexts provide access to aggregates during a use case. They centralize simple checks and share the same instance throughout the scope to avoid loading an aggregate more than once.

# Behaviors

The MediatR pipeline uses two behaviors.

## AuthorizationBehavior

Checks that the user is authenticated.

## ValidationBehavior

Runs validators before the handler, one at a time to avoid concurrent access to the same DbContext.

# Repositories

Handlers use repositories only for writes. For aggregate changes, `GetTrackedByIdAsync()` returns the complete aggregate tracked by Entity Framework. Following budgets and customizing the home page write personal settings without loading the budget.

`GetDashboardQuery` pairs each `BudgetSummary` with its card settings and alphabetical position for reset. `UpdateDashboardPreferencesCommand` receives cards in the selected order and uses the signed-in user's identity. Its validator checks IDs, duplicates, widget flags and version format.

# Query Services

Query services project read results into DTOs and never return domain entities.

# Error handling

Validators return validation errors. Handlers can propagate business exceptions. The interface translates these errors into protocol-specific responses.

# User lifecycle

Administrators can create users without supplying a password.

`CreateUserCommandHandler` generates a 20-character temporary password through `IPasswordGenerator` and passes it to `IUserManager.CreateAsync(...)`. The creation contract never exposes the temporary password. Once the account exists, the handler dispatches `SendUserActivationEmailCommand` and returns the account ID and activation link expiration date.

Two use cases handle activation.

- `SendUserActivationEmailCommand` takes the activation page name, route values, validity period and email subject. Its handler asks `IActivationUrlGenerator` for a token and URL, emails the link and records the send and expiration times in UTC.
- `ActivateUserCommand` validates the account, activation token and password chosen by the user, then delegates activation to `IUserManager`.

The email uses `IDateTimeLocalizer` to display the expiration time in the instance's time zone. Stored values remain in UTC.

In a single transaction, Infrastructure confirms the email address, removes the temporary password, saves the user's chosen password and clears `ActivationEmailSentOn` and `ActivationEmailExpiresOn`.

Email changes and password resets follow separate workflows.

# Email

Application defines email contracts and models independently of any SMTP implementation.

Technical interfaces are grouped under `Abstractions/Email`.

```text
Abstractions/Email
├── IEmailSender
├── IEmailTemplateRenderer
└── ITemplatedEmailSender
```

The `Email` folder contains the message models.

```text
Email
├── EmailAddress
├── EmailAttachment
├── EmailInlineImage
├── EmailMessageBase
├── EmailMessage
├── TemplatedEmailMessage
├── RenderedEmailTemplate
├── EmailTemplates
└── Templates
```

## Direct messages

`EmailMessage` represents a message ready to send. It supports `To`, `Cc` and `Bcc` recipients, plain text and HTML bodies, attachments and inline images in HTML.

The caller owns the attachment and inline image streams, keeps them open until `SendAsync` completes and disposes of them afterwards.

## Templated messages

`TemplatedEmailMessage` describes a message whose body requires rendering. `ITemplatedEmailSender` delegates rendering to `IEmailTemplateRenderer` and delivery to `IEmailSender`.

```text
TemplatedEmailMessage
        ↓
IEmailTemplateRenderer
        ↓
EmailMessage
        ↓
IEmailSender
```

`EmailTemplates` centralizes known template names to avoid scattered string literals. Application has no dependency on MailKit, MimeKit or SMTP.

# Budget category order

`Budget/ReorderCategories` takes a budget ID and an ordered collection of category IDs. Application checks that the budget exists, is editable and has the specified categories. Domain validates and applies the order.

# Transaction use cases

`Transaction/Create` and `Transaction/Update` accept an omitted second account for external transfers. If a second account is supplied for a bank transfer, Application checks that it exists, is open and differs from the primary account. An update preserves the transaction's category, type and primary account.

`Transaction/Reorder` takes both the expected order and the desired order for a category in an editable budget. The handler rejects requests based on a stale order. The budget aggregate validates and applies the complete permutation.
