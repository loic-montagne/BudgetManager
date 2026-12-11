using BudgetManager.Domain.Common;
using BudgetManager.Domain.Entities;
using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

public sealed class BudgetCategoryTests
{
    [Fact]
    public void Create_RejectsBlankName()
        => Assert.Throws<ArgumentException>("name", () => BudgetCategory.Create("  ", null));

    [Fact]
    public void Rename_RejectsBlankNameAndPreservesOriginal()
    {
        var entity = BudgetCategory.Create("Original", null);

        Assert.Throws<ArgumentException>("name", () => entity.Rename("  "));

        Assert.Equal("Original", entity.Name);
    }

    [Fact]
    public void Rename_AcceptsMaximumLengthAfterTrimming()
    {
        var category = BudgetCategory.Create("Original", null);
        var name = new string('A', StringPropertyLengths.NameLength);

        category.Rename($" {name} ");

        Assert.Equal(name, category.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ChangeDescription_ClearingExistingText_RemovesDescription(string? description)
    {
        var category = BudgetCategory.Create("Food", "Groceries");

        category.ChangeDescription(description);

        Assert.Null(category.Description);
        Assert.Equal("Food", category.Name);
    }

    [Fact]
    public void Category_TrimsEditableValues()
    {
        var category = BudgetCategory.Create("  Courses ", "  Alimentation ");

        category.Rename("  Quotidien ");
        category.ChangeDescription("  Dépenses courantes ");

        Assert.Equal("Quotidien", category.Name);
        Assert.Equal("Dépenses courantes", category.Description);
    }

    [Fact]
    public void Create_WhenNameHasMaximumLength_CreatesCategory()
    {
        // Arrange

        var name = new string(
            'C',
            StringPropertyLengths.NameLength);

        // Act

        var category = BudgetCategory.Create(
            name,
            null);

        // Assert

        Assert.Equal(
            name,
            category.Name);
    }

    [Fact]
    public void Create_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var name = new string(
            'C',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            BudgetCategory.Create(
                name,
                null);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }

    [Fact]
    public void Create_WhenDescriptionHasMaximumLength_CreatesCategory()
    {
        // Arrange

        var description = new string(
            'D',
            StringPropertyLengths.DescriptionLength);

        // Act

        var category = BudgetCategory.Create(
            "Catégorie",
            description);

        // Assert

        Assert.Equal(
            description,
            category.Description);
    }

    [Fact]
    public void Create_WhenDescriptionExceedsMaximumLength_Throws()
    {
        // Arrange

        var description = new string(
            'D',
            StringPropertyLengths.DescriptionLength + 1);

        // Act

        var action = () =>
            BudgetCategory.Create(
                "Catégorie",
                description);

        // Assert

        var exception = Assert.Throws<ArgumentException>("description", action);
        Assert.Contains($"{StringPropertyLengths.DescriptionLength}", exception.Message);
    }

    [Fact]
    public void Rename_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var category = BudgetCategory.Create(
            "Catégorie",
            null);

        var name = new string(
            'C',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            category.Rename(name);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }

    [Fact]
    public void ChangeDescription_WhenDescriptionHasMaximumLength_ChangesDescription()
    {
        // Arrange

        var category = BudgetCategory.Create(
            "Catégorie",
            null);

        var description = new string(
            'D',
            StringPropertyLengths.DescriptionLength);

        // Act

        category.ChangeDescription(
            description);

        // Assert

        Assert.Equal(
            description,
            category.Description);
    }

    [Fact]
    public void ChangeDescription_WhenDescriptionExceedsMaximumLength_Throws()
    {
        // Arrange

        var category = BudgetCategory.Create(
            "Catégorie",
            null);

        var description = new string(
            'D',
            StringPropertyLengths.DescriptionLength + 1);

        // Act

        var action = () =>
            category.ChangeDescription(
                description);

        // Assert

        var exception = Assert.Throws<ArgumentException>("description", action);
        Assert.Contains($"{StringPropertyLengths.DescriptionLength}", exception.Message);
    }
}
