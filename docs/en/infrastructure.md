<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/infrastructure.md">Français</a>
</p>

# Infrastructure

[← Back to README](../../README.md)

---

## Purpose

`BudgetManager.Infrastructure` contains the technical dependencies, including Entity Framework Core, repositories, query services, migrations and access to external services.

# Persistence

Entity Framework Core handles entity mapping, aggregate tracking and optimistic concurrency. Configurations implement `IEntityTypeConfiguration<T>`.

`BudgetCategoryAssociation` explicitly links `Budget` and `BudgetCategory`. It has a composite key `(BudgetId, CategoryId)` and an `Order` column. Budget query services project categories in that order.

# Repositories

Repositories implement the interfaces defined in `BudgetManager.Application`. Business commands load the complete aggregates they need. Following budgets and customizing the home page leave the budget version and audit fields unchanged.

The `AddDashboardBudgetPreferences` migration creates the `DashboardBudgetPreferences` table. Its primary key `(UserId, BudgetId)` references `BudgetAccesses` with cascading deletes. Each row stores the position `DisplayOrder` (null after unfollowing), the `VisibleWidgets` bit mask, the `IsCollapsed` setting and a `RowVersion`. The persisted bit values of `DashboardWidget` must stay stable.

Within a serializable transaction, `DashboardPreferencesRepository` checks that the cards exactly match the budgets the user follows and can view, then compares every version before writing. A conflict cancels the entire save. The server returns the saved versions so users can make further changes without reloading the page.

# Query Services

Query services use LINQ projections to return the DTOs Application expects. They always use `AsNoTracking()`.

`BudgetQueries.GetByIdAsync` reads each category's transactions in their persisted display order and derives the bank operations from transactions with a registered origin account. It groups across categories by payment method, origin account ID and destination account ID, then sums the signed amounts. A group can have a zero net amount. Incoming external transfers contribute to budget income and are excluded from these groups. Outgoing external transfers are grouped by their registered origin account and absent destination.

# Concurrency

A `RowVersion` column allows the persistence layer to detect conflicting writes during `SaveChanges()`. The application translates conflicts into user-facing errors.

# Database initialization

At startup, Infrastructure applies pending EF Core migrations and runs the seeders registered in the dependency injection container. Seeders implement `IDataSeeder` and run in the sequence specified by their `Order` property.

## Roles

`RoleSeeder` creates the required application roles before user seeding so roles exist when assigned. It is idempotent and skips existing roles.

## Users

`UsersSeeder` creates one or more initial users from application configuration. You can enable or disable seeding globally and for each configured user. A logical key identifies each user independently of their email address.

```json
{
  "Seed": {
    "Users": {
      "Enabled": true,
      "Users": {
        "BootstrapAdmin": {
          "Enabled": true,
          "Role": "Administrator",
          "Email": "admin@example.com",
          "FirstName": "Admin",
          "LastName": "Bootstrap"
        },
        "TestUser": {
          "Enabled": false,
          "Role": "User",
          "Email": "user@example.com",
          "FirstName": "Test",
          "LastName": "User"
        }
      }
    }
  }
}
```

For each enabled entry, the seeder creates the user through ASP.NET Core Identity if necessary and assigns the configured role. For existing accounts, it ensures role membership without synchronizing other details.

Seeding primarily bootstraps an environment. Once created, a seeded account can be edited or deleted like any other application account.

## Passwords

Never store seeded user passwords in version-controlled configuration files.

In development, use User Secrets on the startup project, `BudgetManager.Web`. As the composition root, it supplies configuration to Infrastructure.

From the solution root, initialize User Secrets once for the Web project.

```powershell
dotnet user-secrets init --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Set or replace a seeded user's password.

```powershell
dotnet user-secrets set "Seed:Users:Users:BootstrapAdmin:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

For a different logical key, replace `BootstrapAdmin` with the key in your configuration.

```powershell
dotnet user-secrets set "Seed:Users:Users:<UserCode>:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Check the current secrets locally.

```powershell
dotnet user-secrets list --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

In PowerShell, leave the `:` separators unescaped inside quoted strings.

In production, use a secure configuration source such as an environment variable or a secret manager. An environment variable takes the following form.

```text
Seed__Users__Users__BootstrapAdmin__Password=<password>
```

ASP.NET Core converts double underscores (`__`) into configuration separators (`:`). Once the bootstrap account exists, you can disable seeding if it is no longer needed.

## Execution order

```text
EF Core migrations
        ↓
RoleSeeder
        ↓
UsersSeeder
```

This ensures the schema is current and the necessary roles exist before user creation.

# Dependency injection

Infrastructure exposes a single registration method.

```csharp
services.AddInfrastructure(...)
```

Other projects need no knowledge of the concrete implementations.

# Email

Infrastructure uses MailKit for SMTP connections and delivery, MimeKit to build MIME messages, embedded resources for HTML and plain text templates and dependency injection to expose services to other layers.

```text
Email
├── Smtp
│   ├── SmtpEmailSender
│   └── SmtpOptions
├── Templates
│   ├── AccountActivation.fr-FR.html / .txt
│   ├── AccountActivation.en-US.html / .txt
│   ├── EmailChangeConfirmation.fr-FR.html / .txt
│   ├── EmailChangeConfirmation.en-US.html / .txt
│   ├── PasswordReset.fr-FR.html / .txt
│   └── PasswordReset.en-US.html / .txt
├── EmailTemplateRenderer
├── HtmlEncoder
└── TemplatedEmailSender
```

## SMTP

`SmtpEmailSender` implements `BudgetManager.Application.Abstractions.Email.IEmailSender`. It supports the following features.

- `To`, `Cc` and `Bcc` recipients
- Plain text and HTML bodies
- Attachments and inline images with Content-ID
- Secure SMTP connections through `SecureSocketOptions`
- Optional SMTP authentication and a configurable timeout
- `CancellationToken` propagation
- Success and error logging without SMTP credentials

SMTP disconnection runs in a cleanup block independent of the request token so cancellation cannot mask a delivery error.

## SMTP configuration

The `Smtp` section can contain the following non-sensitive configuration.

```json
{
  "Smtp": {
    "Host": "smtp.example.com",
    "Port": 587,
    "SecureOptions": "StartTls",
    "Timeout": 10000,
    "FromAddress": "noreply@budgetmanager.net",
    "FromName": "Budget Manager"
  }
}
```

Authentication is optional. Supply both `UserName` and `Password` or omit both. Never commit credentials. In development, store them in the `BudgetManager.Web` project's User Secrets.

```powershell
dotnet user-secrets set "Smtp:UserName" "<username>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
dotnet user-secrets set "Smtp:Password" "<password>" --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Check the settings locally.

```powershell
dotnet user-secrets list --project .\src\BudgetManager.Web\BudgetManager.Web.csproj
```

Startup validation rejects invalid server, port, security mode, timeout, sender or username/password settings.

## Templates

`EmailTemplateRenderer` loads templates embedded in `BudgetManager.Infrastructure.dll`. Each template name must have at least one of these two representations.

```text
<TemplateName>.html
<TemplateName>.txt
```

Placeholders use the following syntax.

```text
{{PropertyName}}
```

The renderer encodes values before inserting them into HTML and preserves them verbatim in plain text. Available templates are `AccountActivation`, `EmailChangeConfirmation` and `PasswordReset`.

## Identity

Custom Identity pages call `ITemplatedEmailSender` directly to share the application's SMTP infrastructure without going through `Microsoft.AspNetCore.Identity.UI.Services.IEmailSender`.

Account activation, password reset and email change confirmation use localized Budget Manager templates. Web localizes the subject lines too.

## Dependency injection

`AddInfrastructure(...)` registers the email services.

```text
IEmailTemplateRenderer
    → EmailTemplateRenderer

IEmailSender
    → SmtpEmailSender

ITemplatedEmailSender
    → TemplatedEmailSender
```

# Identity tokens

Budget Manager uses three Identity token providers so each workflow has its own lifetime.

```text
AccountActivation → confirm the address during account activation
EmailChange       → confirm an email address change
PasswordReset     → reset a forgotten password
```

The `IdentityTokens` section sets the lifetimes.

```json
{
  "IdentityTokens": {
    "AccountActivationLifetime": "7.00:00:00",
    "EmailChangeLifetime": "1.00:00:00",
    "PasswordResetLifetime": "01:00:00"
  }
}
```

The current settings allow seven days, 24 hours and one hour respectively. Startup validation requires all three values to be strictly positive.

The email confirmation provider is reserved for account activation. Email changes and password resets use dedicated providers so their shorter lifetimes leave activation links unaffected.

`ActivationUrlGenerator` implements `IActivationUrlGenerator`. It requests an email confirmation token from ASP.NET Core Identity, encodes it using URL-safe Base64 and adds it to the route values under `activationCode`, overwriting any value supplied by the caller. `IApplicationUrlBuilder` then builds the absolute URL.

# Dates and time zone

The application stores business and technical timestamps in UTC. Writes use `TimeProvider.GetUtcNow()`.

The `Localization` section sets the presentation time zone.

```json
{
  "Localization": {
    "TimeZone": "Europe/Paris"
  }
}
```

Startup validation resolves the identifier through `TimeZoneInfo.FindSystemTimeZoneById(...)`.

`DateTimeLocalizer` implements `IDateTimeLocalizer` to convert a UTC `DateTimeOffset` to the instance time zone only for display or when preparing user-facing content. Stored values remain unchanged. The configured zone's rules handle daylight saving transitions automatically.
