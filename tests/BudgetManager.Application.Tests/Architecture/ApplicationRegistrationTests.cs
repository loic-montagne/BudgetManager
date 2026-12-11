using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Behaviors;
using BudgetManager.Application.Common;
using BudgetManager.Application.Contexts;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class ApplicationRegistrationTests
{
    [Fact]
    public void AddApplication_RejectsMissingCollection()
        => Assert.Throws<ArgumentNullException>("services", () => DependencyInjection.AddApplication(null!));

    [Theory]
    [InlineData(typeof(EntityCacheContext), typeof(EntityCacheContext))]
    [InlineData(typeof(IAccountContext), typeof(AccountContext))]
    [InlineData(typeof(IBankContext), typeof(BankContext))]
    [InlineData(typeof(IBudgetContext), typeof(BudgetContext))]
    [InlineData(typeof(IBudgetCategoryContext), typeof(BudgetCategoryContext))]
    [InlineData(typeof(ITransactionContext), typeof(TransactionContext))]
    [InlineData(typeof(IUserContext), typeof(UserContext))]
    public void Contexts_AreScopedToOneRequest(Type contract, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var registration = Assert.Single(services, descriptor => descriptor.ServiceType == contract);

        Assert.Equal(implementation, registration.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
    }

    [Fact]
    public void Pipeline_AuthorizesBeforeRunningValidation()
    {
        var services = new ServiceCollection().AddApplication();

        var behaviors = services.Where(item => item.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(item => item.ImplementationType);

        Assert.Equal([typeof(AuthorizationBehavior<,>), typeof(ValidationBehavior<,>)], behaviors);
    }

    [Fact]
    public void Preferences_AcceptSupportedValuesRegardlessOfCase()
    {
        Assert.True(SupportedCultures.All.SetEquals(["FR-fr", "en-us"]));
        Assert.True(SupportedThemes.All.SetEquals(["LIGHT", "Dark", "System"]));
    }

    [Theory]
    [InlineData("image/jpeg", "JPG", "JPEG")]
    [InlineData("image/png", "PNG")]
    [InlineData("image/webp", "WEBP")]
    public void PictureFormats_AcceptOnlyMatchingExtensions(string mimeType, params string[] extensions)
    {
        var format = Assert.Single(SupportedPictureFormats.All, value => value.ContentType == mimeType);

        Assert.True(format.FileExtensions.SetEquals(extensions));
    }
}
