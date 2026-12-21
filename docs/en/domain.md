<p align="right">
  🌐 <strong>English</strong> | <a href="../fr/domain.md">Français</a>
</p>

# Domain

[← Back to README](../../README.md)

---

## Purpose

`BudgetManager.Domain` contains only business logic. It enforces business invariants independently of Entity Framework Core, MediatR, ASP.NET Core or any other framework.

# Principles

The domain uses entities, value objects, aggregates, aggregate roots and business exceptions from Domain-Driven Design. All changes go through business methods. External callers cannot set business properties directly.

# Aggregates

The main aggregate roots used by Application include Budget, Bank, Account and BudgetCategory.

`Budget` controls access, associated categories and their display order within the budget, transactions and locking. All changes to these elements go through the budget.

`BudgetCategoryAssociation` links a category to a budget and stores a zero-based `Order` specific to that budget. Adding a category appends it to the list. Removing one shifts subsequent positions down. Reordering requires a complete permutation of the associated categories with no duplicates.

A category can be removed from a budget when it contains no transactions in that budget. Each transaction has an `Order` within its category and budget. New transactions are appended. Reordering requires every transaction in the category exactly once.

A bank transfer requires a registered account. When the second account is omitted, the counterparty is external. The registered account receives the money for income and sends it for an expense. When both accounts are registered, the second account must differ from the first.

The Transfer type requires two distinct internal accounts and uses the Bank Transfer payment method. One transaction in the monthly budget debits the source account and credits the destination. It contributes nothing to the budget income, expense, or balance totals.

# Authorization

The domain always checks business permissions, even when Application has already checked them before running a use case. This prevents incorrect calls from bypassing business rules.

# Validation

The domain checks the preconditions for a valid state.

- Identifiers must be nonempty.
- Required strings must be present.
- Value objects must follow their expected formats.
- Numeric values must fall within allowed ranges.
- Enumeration values must be recognized.

Application also validates input to return detailed errors before running the use case. Domain invariants remain mandatory.

# Exceptions

Domain exceptions represent business rule violations. Never use them for technical failures. The interface converts these exceptions into protocol-specific responses.

# Value objects

Value objects are immutable and enforce their own validity. Examples include IBAN, BIC and UDecimal.
