<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/decisions.md">Français</a>
</p>

# Architectural decisions

[← Back to README](../../README.md)

---

This document records the main design decisions and their rationale.

## Validators can access persistence

Validators use contexts to check preconditions such as entity existence, name uniqueness and associations between aggregates. The domain always checks business rules independently.

## No explicit UnitOfWork

Entity Framework Core already provides a unit of work. Another abstraction would add little value.

## Using contexts

Contexts avoid loading the same aggregate multiple times during a use case and encapsulate simple checks.

## Sequential validation

FluentValidation validators run sequentially to avoid concurrent access to the same DbContext.

## Separate repositories and query services

Writes use repositories. Reads use query services. This allows optimized queries, avoids unnecessary tracking and limits domain dependencies.

## The domain remains the source of truth

Validators improve the user experience. The domain guarantees business invariants by checking them before each mutation.

## Entity equality

Entity equality depends solely on the identifier. This simplifies comparisons while remaining consistent with the business model.

## Optimistic concurrency

The persistence layer detects conflicting writes through a `RowVersion` column. The application translates conflicts into errors that users can act on.

## Email delivery independent of Identity

Application defines its own contracts independently of ASP.NET Core Identity's `IEmailSender`.

- `IEmailSender` sends a prepared message.
- `IEmailTemplateRenderer` renders templates.
- `ITemplatedEmailSender` combines rendering and delivery.

Infrastructure implements SMTP delivery with MailKit and MimeKit. Custom Identity pages use `ITemplatedEmailSender` directly for account activation, password resets and email address changes. The `IdentityEmailSender` adapter has been removed.

This allows reuse outside Identity, confines MailKit and MimeKit to Infrastructure and supports plain text, HTML, attachments and inline images. Templates can evolve without coupling Application to SMTP.

## Embedded HTML and plain text templates

Infrastructure embeds email templates as resources to avoid relying on physical paths that can differ between development and deployment. HTML templates encode dynamic data to prevent accidental HTML injection. Plain text templates leave values unchanged.

## Independent Identity token lifetimes

Account activation, email changes and password resets use three separate token providers. A short password reset lifetime therefore leaves activation links unaffected. Lifetimes are configurable and validated at startup.

## UTC storage and presentation time conversion

Persistence stores dates in UTC. The instance time zone is a presentation setting. `IDateTimeLocalizer` centralizes conversion so that stored data stays independent of local time and `TimeZoneInfo` applies the configured zone's daylight saving rules.
