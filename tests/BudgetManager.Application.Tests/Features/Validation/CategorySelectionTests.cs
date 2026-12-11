using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Features.Budget.AssociateCategories;
using BudgetManager.Application.Features.Budget.AssociateCategory;
using BudgetManager.Application.Features.Budget.DissociateCategory;
using BudgetManager.Application.Features.Budget.ReorderCategories;
using BudgetManager.Domain.Entities;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class CategorySelectionTests
{
    private readonly IBudgetContext budgets = Substitute.For<IBudgetContext>();
    private readonly IBudgetCategoryContext categories = Substitute.For<IBudgetCategoryContext>();
    private readonly Budget budget = Budget.Create("Home", Guid.NewGuid());
    private readonly CancellationToken token = TestContext.Current.CancellationToken;

    public CategorySelectionTests()
    {
        budgets.ExistsAsync(budget.Id, token).Returns(true);
        budgets.GetAsync(budget.Id, token).Returns(budget);
    }

    [Theory]
    [InlineData(true, ErrorCodes.BudgetIdRequired, "required")]
    [InlineData(false, ErrorCodes.BudgetNotExists, "does not exist")]
    public async Task MissingBudget_SkipsAssociationLookup(bool empty, string code, string diagnostic)
    {
        var category = AddCategory("Rent");
        var id = empty ? Guid.Empty : Guid.NewGuid();
        var validator = new AssociateCategoriesCommandValidator(budgets, categories);

        var result = await validator.ValidateAsync(new AssociateCategoriesCommand(id, [category.Id]), token);

        var error = Assert.Single(result.Errors);
        Assert.Equal("BudgetId", error.PropertyName);
        Assert.Equal(code, error.ErrorCode);
        Assert.Contains(diagnostic, error.ErrorMessage);
        await categories.DidNotReceive().GetAsync(category.Id, token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingSelection_RequiresAtLeastOneCategoryForAssociationAndReordering(bool missing)
    {
        Guid[] ids = missing ? null! : [];
        var associate = new AssociateCategoriesCommandValidator(budgets, categories);
        var reorder = new ReorderCategoriesCommandValidator(budgets, categories);

        var first = await associate.ValidateAsync(new AssociateCategoriesCommand(budget.Id, ids), token);
        var second = await reorder.ValidateAsync(new ReorderCategoriesCommand(budget.Id, ids), token);

        foreach (var result in new[] { first, second })
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal("CategoriesIds", error.PropertyName);
            Assert.Equal(ErrorCodes.BudgetBudgetCategoryRequired, error.ErrorCode);
            Assert.Contains("required", error.ErrorMessage);
        }
    }

    [Fact]
    public async Task Associate_DuplicateSelectionIsRejected()
    {
        var category = AddCategory("Rent");
        var validator = new AssociateCategoriesCommandValidator(budgets, categories);

        var result = await validator.ValidateAsync(new AssociateCategoriesCommand(budget.Id, [category.Id, category.Id]), token);

        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorCodes.BudgetBudgetCategoryMustBeUnique, error.ErrorCode);
        Assert.Contains("unique", error.ErrorMessage);
    }

    [Theory]
    [InlineData(true, ErrorCodes.BudgetBudgetCategoryRequired, "required")]
    [InlineData(false, ErrorCodes.BudgetBudgetCategoryNotExists, "must exist")]
    public async Task Associate_ReportsInvalidItemAndContinuesCheckingAssociations(bool empty, string code, string detail)
    {
        var missing = empty ? Guid.Empty : Guid.NewGuid();
        var existing = AddCategory("Rent");
        categories.IsAssociatedToBudgetAsync(existing.Id, budget.Id, token).Returns(true);
        var validator = new AssociateCategoriesCommandValidator(budgets, categories);
        var command = new AssociateCategoriesCommand(budget.Id, [missing, existing.Id]);

        var result = await validator.ValidateAsync(command, token);

        Assert.Contains(result.Errors, e => e.PropertyName == "CategoriesIds[0]"
            && e.ErrorCode == code && e.ErrorMessage.Contains(detail));
        Assert.Contains(result.Errors, e => e.PropertyName == "CategoriesIds"
            && e.ErrorCode == ErrorCodes.BudgetBudgetCategoryAssociated && e.ErrorMessage.Contains("already associated"));
        await categories.DidNotReceive().IsAssociatedToBudgetAsync(missing, budget.Id, token);
    }

    [Fact]
    public async Task UnassociatedCategories_CanBeAddedButNotReordered()
    {
        Guid[] ids = [AddCategory("Rent").Id, AddCategory("Food").Id];
        var associate = new AssociateCategoriesCommandValidator(budgets, categories);
        var reorder = new ReorderCategoriesCommandValidator(budgets, categories);

        var first = await associate.ValidateAsync(new AssociateCategoriesCommand(budget.Id, ids), token);
        var second = await reorder.ValidateAsync(new ReorderCategoriesCommand(budget.Id, ids), token);

        Assert.Empty(first.Errors);
        Assert.Equal(2, second.Errors.Count);
        Assert.All(second.Errors, error =>
        {
            Assert.Equal("CategoriesIds", error.PropertyName);
            Assert.Equal(ErrorCodes.BudgetBudgetCategoryNotAssociated, error.ErrorCode);
            Assert.Contains("not associated", error.ErrorMessage);
        });
    }

    [Theory]
    [InlineData(true, ErrorCodes.BudgetBudgetCategoryIsUsedInBudget, "used in this budget")]
    [InlineData(false, ErrorCodes.BudgetBudgetCategoryNotAssociated, "not associated")]
    public async Task Dissociate_ExplainsWhyCategoryCannotBeRemoved(bool used, string code, string diagnostic)
    {
        var category = AddCategory("Rent");
        var repository = Substitute.For<IBudgetCategoryRepository>();
        categories.IsAssociatedToBudgetAsync(category.Id, budget.Id, token).Returns(used);
        repository.IsUsedAsync(category.Id, budget.Id, token).Returns(used);
        var validator = new DissociateCategoryCommandValidator(budgets, categories, repository);

        var result = await validator.ValidateAsync(new DissociateCategoryCommand(budget.Id, category.Id), token);

        var error = Assert.Single(result.Errors);
        Assert.Equal(code, error.ErrorCode);
        Assert.Contains(diagnostic, error.ErrorMessage);
    }

    [Fact]
    public async Task MissingBudget_PreventsCategoryOperationsAndUsageChecks()
    {
        var category = AddCategory("Rent");
        var repository = Substitute.For<IBudgetCategoryRepository>();
        var associate = new AssociateCategoryCommandValidator(budgets, categories);
        var dissociate = new DissociateCategoryCommandValidator(budgets, categories, repository);
        var reorder = new ReorderCategoriesCommandValidator(budgets, categories);

        var first = await associate.ValidateAsync(new AssociateCategoryCommand(Guid.Empty, category.Id), token);
        var second = await dissociate.ValidateAsync(new DissociateCategoryCommand(Guid.Empty, category.Id), token);
        var third = await reorder.ValidateAsync(new ReorderCategoriesCommand(Guid.Empty, [category.Id]), token);

        foreach (var result in new[] { first, second, third })
            Assert.Equal(ErrorCodes.BudgetIdRequired, Assert.Single(result.Errors).ErrorCode);
        await repository.DidNotReceive().IsUsedAsync(category.Id, Guid.Empty, token);
    }

    [Fact]
    public async Task AssociateSingle_ChecksEditabilityForExistingBudget()
    {
        var category = AddCategory("Rent");
        var validator = new AssociateCategoryCommandValidator(budgets, categories);

        var result = await validator.ValidateAsync(new AssociateCategoryCommand(budget.Id, category.Id), token);

        Assert.Empty(result.Errors);
        await budgets.Received(1).IsEditableAsync(budget.Id, token);
    }

    private BudgetCategory AddCategory(string name)
    {
        var category = BudgetCategory.Create(name, null);
        categories.ExistsAsync(category.Id, token).Returns(true);
        categories.GetAsync(category.Id, token).Returns(category);
        return category;
    }
}
