using BudgetManager.Domain.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Entities.Interfaces;
using BudgetManager.Domain.ValueObjects;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence;

public sealed class ModelConfigurationTests
{
    [Fact]
    public void RelationalModel_MatchesTheLastMigrationSnapshot()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer()
            .EnableServiceProviderCaching(false)
            .Options;
        using var context = new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);

        Assert.False(context.Database.HasPendingModelChanges());
    }

    private static IModel GetModel()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer()
            // Stryker can change the active mutant while reusing the test process.
            .EnableServiceProviderCaching(false)
            .Options;

        using var context = new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);
        return context.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void Account_Iban_IsMappedAsComplexTypeWithExpectedColumnAndLength()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(Account));

        Assert.NotNull(entityType);

        var complexProperty =
            entityType.FindComplexProperty(
                nameof(Account.Iban));

        Assert.NotNull(complexProperty);

        var valueProperty =
            complexProperty.ComplexType.FindProperty(
                nameof(Iban.Value));

        Assert.NotNull(valueProperty);

        // Assert

        Assert.Equal(
            "Iban",
            valueProperty.GetColumnName());

        Assert.Equal(
            34,
            valueProperty.GetMaxLength());

        Assert.False(valueProperty.IsNullable);

        Assert.Equal(
            ApplicationDbContext.StringComparisonCollation,
            valueProperty.GetCollation());
    }

    [Fact]
    public void Bank_Bic_IsMappedAsComplexTypeWithExpectedColumnAndLength()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(Bank));

        Assert.NotNull(entityType);

        var complexProperty =
            entityType.FindComplexProperty(
                nameof(Bank.Bic));

        Assert.NotNull(complexProperty);

        var valueProperty =
            complexProperty.ComplexType.FindProperty(
                nameof(Bic.Value));

        Assert.NotNull(valueProperty);

        // Assert

        Assert.Equal(
            "Bic",
            valueProperty.GetColumnName());

        Assert.Equal(
            11,
            valueProperty.GetMaxLength());

        Assert.False(valueProperty.IsNullable);

        Assert.Equal(
            ApplicationDbContext.StringComparisonCollation,
            valueProperty.GetCollation());
    }

    [Theory]
    [InlineData(typeof(Account), nameof(Account.Name))]
    [InlineData(typeof(Bank), nameof(Bank.Name))]
    [InlineData(typeof(Budget), nameof(Budget.Name))]
    [InlineData(typeof(BudgetCategory), nameof(BudgetCategory.Name))]
    [InlineData(typeof(BudgetCategory), nameof(BudgetCategory.Description))]
    [InlineData(typeof(Transaction), nameof(Transaction.Name))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.UserName))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.Email))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.LastName))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.FirstName))]
    [InlineData(typeof(ApplicationRole), nameof(ApplicationRole.Name))]
    public void SearchableStringProperty_UsesExpectedCollation(
    Type entityType,
    string propertyName)
    {
        // Arrange

        var model = GetModel();

        var metadata =
            model.FindEntityType(
                entityType);

        Assert.NotNull(metadata);

        var property =
            metadata.FindProperty(
                propertyName);

        Assert.NotNull(property);

        // Assert

        Assert.Equal(
            ApplicationDbContext.StringComparisonCollation,
            property.GetCollation());
    }

    [Theory]
    [InlineData(typeof(Account))]
    [InlineData(typeof(Bank))]
    [InlineData(typeof(Budget))]
    [InlineData(typeof(BudgetCategory))]
    public void AggregateRoot_RowVersion_IsConfiguredAsConcurrencyToken(
        Type entityType)
    {
        // Arrange

        var model = GetModel();

        var metadata =
            model.FindEntityType(
                entityType);

        Assert.NotNull(metadata);

        var rowVersion =
            metadata.FindProperty(
                "RowVersion");

        Assert.NotNull(rowVersion);

        // Assert

        Assert.True(
            rowVersion.IsConcurrencyToken);

        Assert.Equal(
            ValueGenerated.OnAddOrUpdate,
            rowVersion.ValueGenerated);
    }

    [Fact]
    public void Transaction_Amount_UsesExpectedPrecisionAndScale()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(Transaction));

        Assert.NotNull(entityType);

        var amount =
            entityType.FindProperty(
                nameof(Transaction.Amount));

        Assert.NotNull(amount);

        // Assert

        Assert.Equal(
            18,
            amount.GetPrecision());

        Assert.Equal(
            2,
            amount.GetScale());

        var converter = amount.GetTypeMapping().Converter;
        Assert.NotNull(converter);
        Assert.Equal(42.15m, converter.ConvertToProvider(new UDecimal(42.15m)));
        Assert.Equal(new UDecimal(42.15m), converter.ConvertFromProvider(42.15m));
    }

    [Fact]
    public void BudgetAccess_OwnerIndex_IsUniqueAndFiltered()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(BudgetAccess));

        Assert.NotNull(entityType);

        var index =
            entityType.GetIndexes()
                .Single(x =>
                    x.Properties.Count == 1 &&
                    x.Properties[0].Name == nameof(BudgetAccess.BudgetId) &&
                    x.IsUnique);

        // Assert

        Assert.Equal(
            "[IsOwner] = 1",
            index.GetFilter());
    }

    [Fact]
    public void Transaction_BudgetRelationship_UsesCascadeDeleteBehavior()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(Transaction));

        Assert.NotNull(entityType);

        var foreignKey =
            entityType.GetForeignKeys()
                .Single(x =>
                    x.Properties.Single().Name ==
                    nameof(Transaction.BudgetId));

        // Assert

        Assert.Equal(
            DeleteBehavior.Cascade,
            foreignKey.DeleteBehavior);
    }

    [Fact]
    public void Transaction_NonAggregateRelationships_UseRestrictDeleteBehavior()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(Transaction));

        Assert.NotNull(entityType);

        var foreignKeys =
            entityType.GetForeignKeys()
                .Where(x =>
                    x.Properties.Single().Name !=
                    nameof(Transaction.BudgetId))
                .ToArray();

        // Assert

        Assert.Equal(
            3,
            foreignKeys.Length);

        Assert.All(
            foreignKeys,
            foreignKey => Assert.Equal(
                DeleteBehavior.Restrict,
                foreignKey.DeleteBehavior));
    }

    [Fact]
    public void BudgetAccess_UserRelationship_UsesRestrictDeleteBehavior()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(BudgetAccess));

        Assert.NotNull(entityType);

        var userForeignKey =
            entityType.GetForeignKeys()
                .Single(x =>
                    x.Properties.Single().Name ==
                    nameof(BudgetAccess.UserId));

        // Assert

        Assert.Equal(
            DeleteBehavior.Restrict,
            userForeignKey.DeleteBehavior);
    }

    [Fact]
    public void BudgetAccess_BudgetRelationship_UsesCascadeDeleteBehavior()
    {
        // Arrange

        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(BudgetAccess));

        Assert.NotNull(entityType);

        var budgetForeignKey =
            entityType.GetForeignKeys()
                .Single(x =>
                    x.Properties.Single().Name ==
                    nameof(BudgetAccess.BudgetId));

        // Assert

        Assert.Equal(
            DeleteBehavior.Cascade,
            budgetForeignKey.DeleteBehavior);
    }

    [Fact]
    public void ApplicationUser_Preferences_HaveExpectedLengthsAndRequiredness()
    {
        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(ApplicationUser));

        Assert.NotNull(entityType);

        var culture =
            entityType.FindProperty(
                nameof(ApplicationUser.PreferredCulture));

        var theme =
            entityType.FindProperty(
                nameof(ApplicationUser.PreferredTheme));

        Assert.NotNull(culture);
        Assert.NotNull(theme);

        Assert.Equal(10, culture.GetMaxLength());
        Assert.False(culture.IsNullable);

        Assert.Equal(10, theme.GetMaxLength());
        Assert.True(theme.IsNullable);
    }

    [Fact]
    public void ApplicationUserProfilePicture_IsOneToOneWithUserAndUsesCascadeDelete()
    {
        var model = GetModel();

        var entityType =
            model.FindEntityType(
                typeof(ApplicationUserProfilePicture));

        Assert.NotNull(entityType);

        var primaryKey =
            entityType.FindPrimaryKey();

        Assert.NotNull(primaryKey);
        Assert.Equal(
            nameof(ApplicationUserProfilePicture.UserId),
            Assert.Single(primaryKey.Properties).Name);

        var contentType =
            entityType.FindProperty(
                nameof(ApplicationUserProfilePicture.ContentType));

        Assert.NotNull(contentType);
        Assert.Equal(50, contentType.GetMaxLength());
        Assert.False(contentType.IsNullable);
        Assert.Equal(ApplicationDbContext.StringComparisonCollation, contentType.GetCollation());

        var content = entityType.FindProperty(nameof(ApplicationUserProfilePicture.Content));
        Assert.NotNull(content);
        Assert.False(content.IsNullable);

        var foreignKey =
            Assert.Single(entityType.GetForeignKeys());

        Assert.Equal(
            DeleteBehavior.Cascade,
            foreignKey.DeleteBehavior);

        Assert.True(
            foreignKey.IsUnique);
        Assert.Equal(typeof(ApplicationUser), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(ApplicationUserProfilePicture.UserId), Assert.Single(foreignKey.Properties).Name);
    }

    [Theory]
    [InlineData(typeof(Account), nameof(Account.Name))]
    [InlineData(typeof(Bank), nameof(Bank.Name))]
    [InlineData(typeof(Budget), nameof(Budget.Name))]
    [InlineData(typeof(BudgetCategory), nameof(BudgetCategory.Name))]
    public void EntityName_IsRequiredBoundedAndUnique(Type entityType, string propertyName)
    {
        var entity = GetModel().FindEntityType(entityType);
        Assert.NotNull(entity);
        var name = entity.FindProperty(propertyName);
        Assert.NotNull(name);

        Assert.False(name.IsNullable);
        Assert.Equal(StringPropertyLengths.NameLength, name.GetMaxLength());
        var index = Assert.Single(entity.GetIndexes(), candidate => candidate.Properties.SequenceEqual([name]));
        Assert.True(index.IsUnique);
    }

    [Theory]
    [InlineData(typeof(BudgetCategory), nameof(BudgetCategory.Description), StringPropertyLengths.DescriptionLength)]
    [InlineData(typeof(Transaction), nameof(Transaction.Name), StringPropertyLengths.NameLength)]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.UserName), StringPropertyLengths.EmailLength)]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.Email), StringPropertyLengths.EmailLength)]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.PhoneNumber), StringPropertyLengths.PhoneNumberLength)]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.LastName), StringPropertyLengths.LastNameLength)]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.FirstName), StringPropertyLengths.FirstNameLength)]
    public void TextColumn_UsesTheDomainLengthLimit(Type entityType, string propertyName, int length)
    {
        var entity = GetModel().FindEntityType(entityType);
        Assert.NotNull(entity);
        var property = entity.FindProperty(propertyName);
        Assert.NotNull(property);

        Assert.Equal(length, property.GetMaxLength());
    }

    [Theory]
    [InlineData(typeof(Account))]
    [InlineData(typeof(Bank))]
    [InlineData(typeof(Budget))]
    [InlineData(typeof(BudgetCategory))]
    [InlineData(typeof(Transaction))]
    public void DomainEntity_UsesTheIdAssignedByTheDomain(Type entityType)
    {
        var entity = GetModel().FindEntityType(entityType);
        Assert.NotNull(entity);
        var key = entity.FindPrimaryKey();
        Assert.NotNull(key);
        var id = Assert.Single(key.Properties);

        Assert.Equal(nameof(IEntity.Id), id.Name);
        Assert.Equal(ValueGenerated.Never, id.ValueGenerated);
    }

    [Theory]
    [InlineData(typeof(BudgetAccess))]
    [InlineData(typeof(Transaction))]
    [InlineData(typeof(ApplicationUser))]
    [InlineData(typeof(ApplicationUserProfilePicture))]
    public void AuditableEntity_RequiresTheFourAuditColumns(Type entityType)
    {
        var entity = GetModel().FindEntityType(entityType);
        Assert.NotNull(entity);

        string[] columns = [nameof(IAuditable.CreatedOn), nameof(IAuditable.CreatedBy),
            nameof(IAuditable.UpdatedOn), nameof(IAuditable.UpdatedBy)];
        foreach (var column in columns)
        {
            var property = entity.FindProperty(column);
            Assert.NotNull(property);
            Assert.False(property.IsNullable);
        }
    }

    [Fact]
    public void BudgetAccess_KeyIdentifiesOneUserPerBudget()
    {
        var entity = GetModel().FindEntityType(typeof(BudgetAccess));
        Assert.NotNull(entity);
        var key = entity.FindPrimaryKey();
        Assert.NotNull(key);

        Assert.Equal([nameof(BudgetAccess.UserId), nameof(BudgetAccess.BudgetId)],
            key.Properties.Select(property => property.Name));
    }

    [Fact]
    public void CategoryAssociation_KeyIdentifiesOneCategoryPerBudget()
    {
        var entity = GetModel().FindEntityType(typeof(BudgetCategoryAssociation));
        Assert.NotNull(entity);
        var key = entity.FindPrimaryKey();
        Assert.NotNull(key);

        Assert.Equal([nameof(BudgetCategoryAssociation.BudgetId), nameof(BudgetCategoryAssociation.CategoryId)],
            key.Properties.Select(property => property.Name));
    }

    [Theory]
    [InlineData(typeof(Account), nameof(Account.BankId), typeof(Bank), DeleteBehavior.Restrict)]
    [InlineData(typeof(BudgetCategoryAssociation), nameof(BudgetCategoryAssociation.BudgetId), typeof(Budget), DeleteBehavior.Cascade)]
    [InlineData(typeof(BudgetCategoryAssociation), nameof(BudgetCategoryAssociation.CategoryId), typeof(BudgetCategory), DeleteBehavior.Restrict)]
    public void RequiredRelationships_UseTheExpectedForeignKeyAndDeletionRule(
        Type dependentType, string propertyName, Type principalType, DeleteBehavior deleteBehavior)
    {
        var entity = GetModel().FindEntityType(dependentType);
        Assert.NotNull(entity);
        var foreignKey = Assert.Single(entity.GetForeignKeys(),
            key => key.Properties.Count == 1 && key.Properties[0].Name == propertyName);

        Assert.Equal(principalType, foreignKey.PrincipalEntityType.ClrType);
        Assert.True(foreignKey.IsRequired);
        Assert.Equal(deleteBehavior, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void Transaction_NameIsUniqueWithinTheBudgetAndCategory()
    {
        var entity = GetModel().FindEntityType(typeof(Transaction));
        Assert.NotNull(entity);
        string[] columns = [nameof(Transaction.BudgetId), nameof(Transaction.CategoryId), nameof(Transaction.Name)];

        var index = Assert.Single(entity.GetIndexes(),
            candidate => candidate.Properties.Select(property => property.Name).SequenceEqual(columns));

        Assert.True(index.IsUnique);
    }

    [Theory]
    [InlineData(typeof(Transaction), nameof(Transaction.Name))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.LastName))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.LastName), nameof(ApplicationUser.FirstName))]
    [InlineData(typeof(ApplicationUser), nameof(ApplicationUser.FirstName), nameof(ApplicationUser.LastName))]
    public void SearchIndex_UsesTheExpectedColumnOrder(Type entityType, params string[] columns)
    {
        var entity = GetModel().FindEntityType(entityType);
        Assert.NotNull(entity);

        var index = Assert.Single(entity.GetIndexes(),
            candidate => candidate.Properties.Select(property => property.Name).SequenceEqual(columns));

        Assert.False(index.IsUnique);
    }
}
