using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Account.GetAll;
using BudgetManager.Application.Features.Budget.AssociateCategories;
using BudgetManager.Application.Features.Budget.Create;
using BudgetManager.Application.Features.Budget.Delete;
using BudgetManager.Application.Features.Budget.DissociateCategory;
using BudgetManager.Application.Features.Budget.GetById;
using BudgetManager.Application.Features.Budget.GetAccesses;
using BudgetManager.Application.Features.Budget.Lock;
using BudgetManager.Application.Features.Budget.ReorderCategories;
using BudgetManager.Application.Features.Budget.SetFollowed;
using BudgetManager.Application.Features.Budget.Unlock;
using BudgetManager.Application.Features.Budget.Update;
using BudgetManager.Application.Features.Budget.UpdateAccesses;
using BudgetManager.Application.Features.Budget.TransferOwnership;
using BudgetManager.Application.Features.User.FindForBudgetSharing;
using BudgetManager.Application.Features.Transaction.Create;
using BudgetManager.Application.Features.Transaction.Delete;
using BudgetManager.Application.Features.Transaction.GetById;
using BudgetManager.Application.Features.Transaction.Reorder;
using BudgetManager.Application.Features.Transaction.Update;
using BudgetManager.Domain.Enums;
using BudgetManager.Application.Features.BudgetCategory.GetAll;
using BudgetManager.Web.Models.Budget;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using System.Globalization;
using System.Security.Claims;

namespace BudgetManager.Web.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public class BudgetController(ISender sender, IStringLocalizer<SharedResource> sharedLocalizer, IBusinessErrorLocalizer businessErrorLocalizer) : SenderController(sender, sharedLocalizer, businessErrorLocalizer)
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid id)
    {
        var budget = await _sender.Send(
            new GetBudgetByIdQuery(id),
            HttpContext.RequestAborted);

        return View(budget);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new BudgetFormModel());
    }

    [HttpGet]
    public async Task<IActionResult> GetEditPartial(Guid id)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), HttpContext.RequestAborted);

        ViewData["Edit"] = true;
        ViewData["ShowDetails"] = false;

        return PartialView("_BudgetPartial", new BudgetFormModel()
        {
            Id = budget.Id,
            Name = budget.Name
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetDetailsPartial(Guid id)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), HttpContext.RequestAborted);

        ViewData["Edit"] = true;
        ViewData["ShowDetails"] = true;

        return PartialView("_BudgetPartial", new BudgetFormModel()
        {
            Id = budget.Id,
            Name = budget.Name,
            CreatedBy = string.IsNullOrWhiteSpace(budget.CreatedByName) ? _sharedLocalizer["Value.User.System"] : budget.CreatedByName,
            CreatedOn = budget.CreatedOn,
            UpdatedBy = string.IsNullOrWhiteSpace(budget.UpdatedByName) ? _sharedLocalizer["Value.User.System"] : budget.UpdatedByName,
            UpdatedOn = budget.UpdatedOn,
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetCategoriesPartial(Guid id)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), HttpContext.RequestAborted);
        var categories = await _sender.Send(new GetAllBudgetCategoriesQuery(), HttpContext.RequestAborted);
        categories = [.. categories.OrderBy(x => x.Name)];
               
        return PartialView("_CategoriesPartial", new BudgetCategoriesFormModel()
        {
            Id = budget.Id,
            Categories = [.. categories.Select(x => new BudgetCategoryFormModel()
            {
                Id = x.Id,
                Name= x.Name,
                IsAssociated = budget.Categories.Any(c => c.Id == x.Id),
            })]
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetCreateTransactionPartial(Guid id, Guid categoryId)
    {
        var cancellationToken = HttpContext.RequestAborted;
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), cancellationToken);
        if (budget.IsLocked || !budget.CurrentUserPermissions.Contains(Permission.Edit))
            return Forbid();

        var category = budget.Categories.SingleOrDefault(category => category.Id == categoryId);
        if (category is null)
            return NotFound();

        var accounts = await _sender.Send(new GetAllAccountsQuery(), cancellationToken);
        return PartialView("_TransactionPartial", new BudgetTransactionFormModel
        {
            BudgetId = id,
            CategoryId = categoryId,
            CategoryName = category.Name,
            Type = TransactionType.Expense,
            Accounts = [.. accounts.Where(account => !account.IsClosed)
                .OrderBy(account => account.Name).ThenBy(account => account.BankName).ThenBy(account => account.Id)]
        });
    }

    [HttpGet]
    public Task<IActionResult> GetEditTransactionPartial(Guid id, Guid transactionId) =>
        GetTransactionPartial(id, transactionId, readOnly: false);

    [HttpGet]
    public Task<IActionResult> GetTransactionDetailsPartial(Guid id, Guid transactionId) =>
        GetTransactionPartial(id, transactionId, readOnly: true);

    [HttpGet]
    public async Task<IActionResult> GetAccessesPartial(Guid id)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), HttpContext.RequestAborted);
        if (!budget.CurrentUserPermissions.Contains(Permission.Share))
            return Forbid();

        var accesses = await _sender.Send(new GetBudgetAccessesQuery(id), HttpContext.RequestAborted);
        var currentUserId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var identityId) ? identityId : Guid.Empty;
        var currentUserPermissions = budget.CurrentUserPermissions.Aggregate(Permission.None, (all, permission) => all | permission);
        var currentUserIsOwner = accesses.Any(access => access.User.Id == currentUserId && access.IsOwner);

        return PartialView("_AccessesPartial", new BudgetAccessesFormModel
        {
            Id = id,
            Name = budget.Name,
            RowVersion = budget.RowVersion,
            CurrentUserId = currentUserId,
            CurrentUserPermissions = currentUserPermissions,
            CurrentUserIsOwner = currentUserIsOwner,
            Accesses = accesses.Select(access =>
            {
                var permissions = access.Permissions.Aggregate(Permission.None, (all, permission) => all | permission);
                var canManage = access.User.Id != currentUserId && !access.IsOwner
                    && (currentUserIsOwner
                        || ((currentUserPermissions & Permission.Share) != Permission.None
                            && !access.Permissions.Contains(Permission.Share)
                            && (permissions & ~currentUserPermissions) == Permission.None));
                return new BudgetAccessFormModel
                {
                    UserId = access.User.Id,
                    Email = access.User.UserName,
                    DisplayName = $"{access.User.FirstName} {access.User.LastName}".Trim(),
                    IsOwner = access.IsOwner,
                    CanManage = canManage,
                    View = (permissions & Permission.View) != Permission.None,
                    Edit = (permissions & Permission.Edit) != Permission.None,
                    Share = (permissions & Permission.Share) != Permission.None,
                    Lock = (permissions & Permission.Lock) != Permission.None
                };
            }).OrderByDescending(access => access.IsOwner).ThenBy(access => access.DisplayName).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> FindShareUser(string email, Guid budgetId)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(budgetId), HttpContext.RequestAborted);
        if (!budget.CurrentUserPermissions.Contains(Permission.Share))
            return Forbid();

        var accesses = await _sender.Send(new GetBudgetAccessesQuery(budgetId), HttpContext.RequestAborted);
        var user = await _sender.Send(new FindUserForBudgetSharingByEmailQuery(email), HttpContext.RequestAborted);
        if (user is null)
            return NotFound();
        if (accesses.Any(access => access.User.Id == user.Id))
            return Conflict();
        return Json(user);
    }

    [HttpGet]
    public async Task<IActionResult> GetTransferOwnershipPartial(Guid id)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), HttpContext.RequestAborted);
        if (!budget.IsCurrentUserOwner) return Forbid();
        var accesses = await _sender.Send(new GetBudgetAccessesQuery(id), HttpContext.RequestAborted);
        return PartialView("_TransferOwnershipPartial", new BudgetTransferOwnershipFormModel
        {
            Id = id,
            Name = budget.Name,
            RowVersion = budget.RowVersion,
            Members = accesses.Where(x => !x.IsOwner && x.EmailConfirmed).Select(x => new BudgetTransferOwnershipMemberModel
            {
                Id = x.User.Id,
                Email = x.User.UserName,
                DisplayName = $"{x.User.FirstName} {x.User.LastName}".Trim()
            }).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> FindTransferOwnershipUser(string email, Guid budgetId)
    {
        var budget = await _sender.Send(new GetBudgetByIdQuery(budgetId), HttpContext.RequestAborted);
        if (!budget.IsCurrentUserOwner) return Forbid();
        var user = await _sender.Send(new FindUserForBudgetSharingByEmailQuery(email), HttpContext.RequestAborted);
        var currentUserId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var identityId)
            ? identityId
            : Guid.Empty;
        if (user is null) return NotFound();
        if (user.Id == currentUserId) return Conflict();
        return Json(user);
    }

    [HttpPost]
    public async Task<JsonResult> TransferOwnership(Guid id, Guid userId, byte[]? rowVersion)
    {
        return await Send(new TransferBudgetOwnershipCommand(id, userId) { RowVersion = rowVersion ?? [] });
    }



    [HttpPost]
    public async Task<IActionResult> Create(BudgetFormModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        try
        {
            var budgetId = await _sender.Send(
                new CreateBudgetCommand(model.Name),
                HttpContext.RequestAborted);

            return RedirectToAction(nameof(Index), new { id = budgetId });
        }
        catch (BadRequestException ex)
        {
            foreach (var error in ex.ValidationErrors)
            {
                ModelState.AddModelError(
                    error.PropertyName,
                    _businessErrorLocalizer.Localize(error));
            }

            return View(model);
        }
    }

    [HttpPost]
    public async Task<JsonResult> Update(BudgetFormModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return await Send(new UpdateBudgetCommand(model.Id ?? Guid.Empty, model.Name));
    }

    [HttpPost]
    public async Task<JsonResult> Delete(Guid id)
    {
        return await Send(new DeleteBudgetCommand(id));
    }

    [HttpPost]
    public async Task<JsonResult> SetFollowed(Guid id, bool? isFollowed)
    {
        if (!ModelState.IsValid || id == Guid.Empty || isFollowed is null)
            return Json(new { Success = false });

        return await Send(new SetBudgetFollowedCommand(id, isFollowed.Value));
    }

    [HttpPost]
    public async Task<JsonResult> Lock(Guid id)
    {
        return await Send(new LockBudgetCommand(id));
    }

    [HttpPost]
    public async Task<JsonResult> Unlock(Guid id)
    {
        return await Send(new UnlockBudgetCommand(id));
    }

    [HttpPost]
    public async Task<JsonResult> AssociateCategories(BudgetCategoriesFormModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return await Send(new AssociateCategoriesCommand(model.Id, model.CategoriesIds));
    }

    [HttpPost]
    public async Task<JsonResult> CreateTransaction(BudgetTransactionFormModel model)
    {
        var amount = ReadTransactionAmount(model.Amount);
        if (!ModelState.IsValid)
            return TransactionFormErrors();

        return await Send(new CreateTransactionCommand(model.BudgetId, model.CategoryId, model.AccountId,
            model.Name ?? string.Empty, model.Type, amount, model.Method ?? (PaymentMethod)(-1), model.TransferAccountId),
            TransactionFormField);
    }

    [HttpPost]
    public async Task<JsonResult> UpdateTransaction(BudgetTransactionFormModel model)
    {
        var amount = ReadTransactionAmount(model.Amount);
        if (!ModelState.IsValid)
            return TransactionFormErrors();

        return await Send(new UpdateTransactionCommand(model.BudgetId, model.TransactionId ?? Guid.Empty,
            model.Name ?? string.Empty, amount, model.Method ?? (PaymentMethod)(-1), model.TransferAccountId),
            TransactionFormField);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteTransaction(Guid id, Guid transactionId)
    {
        if (!ModelState.IsValid)
            return BadRequest();

        return await Send(new DeleteTransactionCommand(id, transactionId));
    }

    [HttpPost]
    public async Task<IActionResult> DissociateCategory(Guid id, Guid categoryId)
    {
        if (!ModelState.IsValid)
            return BadRequest();

        return await Send(new DissociateCategoryCommand(id, categoryId));
    }

    [HttpPost]
    public async Task<IActionResult> ReorderCategories(Guid id, [FromForm] Guid[] categoriesIds, [FromForm] Guid[] expectedCategoriesIds)
    {
        if (!ModelState.IsValid || categoriesIds.Length != expectedCategoriesIds.Length)
            return BadRequest();

        return await Send(new ReorderCategoriesCommand(id, categoriesIds)
        {
            ExpectedCategoriesIds = expectedCategoriesIds
        });
    }

    [HttpPost]
    public async Task<IActionResult> ReorderTransactions(Guid id, Guid categoryId, [FromForm] Guid[] transactionsIds, [FromForm] Guid[] expectedTransactionsIds)
    {
        if (!ModelState.IsValid || transactionsIds.Length != expectedTransactionsIds.Length)
            return BadRequest();

        return await Send(new ReorderTransactionsCommand(id, categoryId, transactionsIds, expectedTransactionsIds));
    }

    [HttpPost]
    public async Task<JsonResult> UpdateAccesses(UpdateBudgetAccessesFormModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var updates = model.Accesses
            .Select(access => new BudgetAccessUpdate(access.UserId, access.IsRemoved
                ? Permission.None
                : Permission.View
                    | (access.Edit ? Permission.Edit : Permission.None)
                    | (access.Share ? Permission.Share : Permission.None)
                    | (access.Lock ? Permission.Lock : Permission.None)))
            .ToArray();
        return await Send(new UpdateBudgetAccessesCommand(model.Id, updates) { RowVersion = model.RowVersion });
    }

    private async Task<IActionResult> GetTransactionPartial(Guid id, Guid transactionId, bool readOnly)
    {
        var cancellationToken = HttpContext.RequestAborted;
        var budget = await _sender.Send(new GetBudgetByIdQuery(id), cancellationToken);
        if (readOnly ? !budget.IsLocked : budget.IsLocked || !budget.CurrentUserPermissions.Contains(Permission.Edit))
            return Forbid();

        if (!budget.Transactions.Any(transaction => transaction.Id == transactionId))
            return NotFound();

        var transaction = await _sender.Send(new GetTransactionByIdQuery(transactionId), cancellationToken);
        var accounts = readOnly ? [] : await _sender.Send(new GetAllAccountsQuery(), cancellationToken);

        ViewData["Edit"] = true;
        return PartialView("_TransactionPartial", new BudgetTransactionFormModel
        {
            BudgetId = id,
            TransactionId = transaction.Id,
            CategoryName = transaction.Category.Name,
            AccountId = transaction.Account.Id,
            AccountLabel = $"{transaction.Account.Name} ({transaction.Account.BankName})",
            Name = transaction.Name,
            Type = transaction.Type,
            Amount = transaction.Amount.ToString("F2", CultureInfo.CurrentCulture),
            Method = transaction.Method,
            TransferAccountId = transaction.TransferAccount?.Id,
            TransferAccountLabel = transaction.TransferAccount is { } transfer ? $"{transfer.Name} ({transfer.BankName})" : null,
            Accounts = [.. accounts.Where(account => !account.IsClosed || account.Id == transaction.TransferAccount?.Id)
                .OrderBy(account => account.Name).ThenBy(account => account.BankName).ThenBy(account => account.Id)],
            IsReadOnly = readOnly,
            CreatedBy = string.IsNullOrWhiteSpace(transaction.CreatedByName) ? _sharedLocalizer["Value.User.System"] : transaction.CreatedByName,
            CreatedOn = transaction.CreatedOn,
            UpdatedBy = string.IsNullOrWhiteSpace(transaction.UpdatedByName) ? _sharedLocalizer["Value.User.System"] : transaction.UpdatedByName,
            UpdatedOn = transaction.UpdatedOn
        });
    }

    private JsonResult TransactionFormErrors() => Json(new
    {
        Success = false,
        InvalidControls = ModelState.Where(field => field.Value?.Errors.Count > 0).Select(field => new
        {
            Name = TransactionFormField(field.Key),
            Text = _sharedLocalizer[field.Key == nameof(BudgetTransactionFormModel.Amount) ? "Error.TransactionAmountFormat" : "Error.InvalidValue"].Value
        })
    });

    private decimal ReadTransactionAmount(string? value)
    {
        const NumberStyles amountStyles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
        var amount = 0m;
        if (!string.IsNullOrWhiteSpace(value) &&
            (!decimal.TryParse(value.Trim(), amountStyles, CultureInfo.CurrentCulture, out amount)
                || amount > 9_999_999_999_999_999.99m || decimal.Round(amount, 2) != amount))
        {
            ModelState.AddModelError(nameof(BudgetTransactionFormModel.Amount), _sharedLocalizer["Error.TransactionAmountFormat"]);
        }

        return amount;
    }

    private static string TransactionFormField(string propertyName) =>
        propertyName is nameof(BudgetTransactionFormModel.BudgetId)
            or nameof(BudgetTransactionFormModel.CategoryId)
            or nameof(BudgetTransactionFormModel.TransactionId) ? string.Empty : propertyName;
}
