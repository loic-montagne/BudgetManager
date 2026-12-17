using AccountByIdDto = BudgetManager.Application.Features.Account.GetById.AccountDto;
using AccountBankDto = BudgetManager.Application.Features.Account.GetById.BankDto;
using BankByIdDto = BudgetManager.Application.Features.Bank.GetById.BankDto;
using CategoryByIdDto = BudgetManager.Application.Features.BudgetCategory.GetById.BudgetCategoryDto;

using BudgetManager.Application.Features.Account.GetById;
using BudgetManager.Application.Features.Bank.GetAll;
using BudgetManager.Application.Features.Bank.GetById;
using BudgetManager.Application.Features.BudgetCategory.GetById;
using BudgetManager.Web.Controllers;
using BudgetManager.Web.Models.Account;
using BudgetManager.Web.Models.Bank;
using BudgetManager.Web.Models.BudgetCategory;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Controllers;

public sealed class EditPartialControllerTests
{
    [Fact]
    public async Task Index_WhenBanksAreAvailable_OrdersFilterByNameAndPreservesIdentifiers()
    {
        var sender = Substitute.For<ISender>();
        var alpha = Guid.NewGuid();
        var beta = Guid.NewGuid();
        sender.Send(Arg.Any<GetAllBanksQuery>(), TestContext.Current.CancellationToken).Returns(new[]
        {
            new BudgetManager.Application.Features.Bank.GetAll.BankDto(beta, "Beta", "BBBBBBBB", 1),
            new BudgetManager.Application.Features.Bank.GetAll.BankDto(alpha, "Alpha", "AAAAAAAA", 0)
        });
        var localizer = Localizer();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var controller = Attach(new AccountController(sender, localizer, Errors()));

        Assert.IsType<ViewResult>(await controller.Index());

        var banks = Assert.IsAssignableFrom<IEnumerable<SelectListItem>>(controller.ViewData["BanksList"]);
        Assert.Equal(["Alpha", "Beta"], banks.Select(x => x.Text));
        Assert.Equal([alpha.ToString(), beta.ToString()], banks.Select(x => x.Value));
    }

    [Fact]
    public async Task Index_WhenBankListIsUnavailable_StillOffersStatusFilters()
    {
        var sender = SenderWithoutBankList();
        var localizer = Localizer();
        localizer["Value.All.Masculine"].Returns(new LocalizedString("Value.All.Masculine", "All accounts"));
        localizer["Value.Active.Masculine.Plurial"].Returns(new LocalizedString("Value.Active.Masculine.Plurial", "Active accounts"));
        localizer["Value.Closed.Masculine.Plurial"].Returns(new LocalizedString("Value.Closed.Masculine.Plurial", "Closed accounts"));
        var controller = Attach(new AccountController(sender, localizer, Errors()));

        Assert.IsType<ViewResult>(await controller.Index());

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<SelectListItem>>(controller.ViewData["BanksList"]));
        var states = Assert.IsAssignableFrom<IEnumerable<SelectListItem>>(controller.ViewData["StatesList"]);
        Assert.Collection(states,
            state => Assert.Equal(("", "All accounts"), (state.Value, state.Text)),
            state => Assert.Equal(("false", "Active accounts"), (state.Value, state.Text)),
            state => Assert.Equal(("true", "Closed accounts"), (state.Value, state.Text)));
    }

    [Fact]
    public async Task AddAccount_WhenBankListIsUnavailable_DoesNotInventSelection()
    {
        var controller = Attach(new AccountController(SenderWithoutBankList(), Localizer(), Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetAddPartial());

        var account = Assert.IsType<AccountFormModel>(result.Model);
        Assert.Empty(account.Banks);
        Assert.Equal(Guid.Empty, account.BankId);
    }

    [Fact]
    public async Task AddAccount_WhenBanksAreUnsorted_PreselectsFirstDisplayedBank()
    {
        var sender = Substitute.For<ISender>();
        var first = Guid.NewGuid();
        sender.Send(Arg.Any<GetAllBanksQuery>(), TestContext.Current.CancellationToken).Returns(new[]
        {
            new BudgetManager.Application.Features.Bank.GetAll.BankDto(Guid.NewGuid(), "Beta", "BBBBBBBB", 1),
            new BudgetManager.Application.Features.Bank.GetAll.BankDto(first, "Alpha", "AAAAAAAA", 0)
        });
        var controller = Attach(new AccountController(sender, Localizer(), Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetAddPartial());

        Assert.Equal("_AccountPartial", result.ViewName);
        var account = Assert.IsType<AccountFormModel>(result.Model);
        Assert.Equal(first, account.BankId);
        Assert.Equal(first.ToString(), account.Banks.First().Value);
    }

    [Fact]
    public async Task EditAccount_WhenBankListIsUnavailable_KeepsExistingBank()
    {
        var sender = SenderWithoutBankList();
        var id = Guid.NewGuid();
        var bank = new AccountBankDto(Guid.NewGuid(), "Bank", "ABCDEFGH");
        sender.Send(Arg.Any<GetAccountByIdQuery>(), TestContext.Current.CancellationToken)
            .Returns(new AccountByIdDto(id, "Checking", false, "FR761", bank,
                Guid.NewGuid(), "Creator", DateTimeOffset.UtcNow, Guid.NewGuid(), "Updater", DateTimeOffset.UtcNow));
        var controller = Attach(new AccountController(sender, Localizer(), Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(id));

        var account = Assert.IsType<AccountFormModel>(result.Model);
        Assert.Empty(account.Banks);
        Assert.Equal(bank.Id, account.BankId);
        Assert.Equal(id, account.Id);
    }

    private static ISender SenderWithoutBankList()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetAllBanksQuery>(), TestContext.Current.CancellationToken)
            .Returns(Task.FromResult<IReadOnlyCollection<BudgetManager.Application.Features.Bank.GetAll.BankDto>>(null!));
        return sender;
    }

    [Theory]
    [InlineData("", " ")]
    [InlineData(" ", "")]
    public async Task AccountEdit_WhenAuditNamesAreBlank_DisplaysSystemForBothActors(string creator, string updater)
    {
        var sender = Substitute.For<ISender>();
        var localizer = Localizer();
        localizer["Value.User.System"].Returns(new LocalizedString("Value.User.System", "System"));
        var id = Guid.NewGuid();
        var bank = new AccountBankDto(Guid.NewGuid(), "Bank", "ABCDEFGH");
        sender.Send(Arg.Any<GetAccountByIdQuery>(), TestContext.Current.CancellationToken)
            .Returns(new AccountByIdDto(id, "Checking", false, "FR761", bank,
                Guid.Empty, creator, DateTimeOffset.UtcNow, Guid.Empty, updater, DateTimeOffset.UtcNow));
        sender.Send(Arg.Any<GetAllBanksQuery>(), TestContext.Current.CancellationToken)
            .Returns(Array.Empty<BudgetManager.Application.Features.Bank.GetAll.BankDto>());
        var controller = Attach(new AccountController(sender, localizer, Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(id));

        var account = Assert.IsType<AccountFormModel>(result.Model);
        Assert.Equal("System", account.CreatedBy);
        Assert.Equal("System", account.UpdatedBy);
        Assert.Equal(bank.Id, account.BankId);
    }

    [Fact]
    public async Task AccountGetAddPartial_WhenNoBanksExist_DoesNotPreselectABank()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetAllBanksQuery>(), TestContext.Current.CancellationToken)
            .Returns(Array.Empty<BudgetManager.Application.Features.Bank.GetAll.BankDto>());
        var controller = Attach(new AccountController(sender, Localizer(), Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetAddPartial());

        var account = Assert.IsType<AccountFormModel>(result.Model);
        Assert.Empty(account.Banks);
        Assert.Equal(Guid.Empty, account.BankId);
        Assert.False(Assert.IsType<bool>(controller.ViewData["Edit"]));
    }

    [Theory]
    [InlineData("", "Updater", "System", "Updater")]
    [InlineData("Creator", " ", "Creator", "System")]
    public async Task BankGetEditPartial_MapsDtoAndAuditFields(
        string creator, string updater, string expectedCreator, string expectedUpdater)
    {
        var sender = Substitute.For<ISender>();
        var localizer = Localizer();
        localizer["Value.User.System"].Returns(new LocalizedString("Value.User.System", "System"));
        var id = Guid.NewGuid();
        var createdOn = DateTimeOffset.UtcNow.AddDays(-2);
        var updatedOn = DateTimeOffset.UtcNow.AddDays(-1);
        sender.Send(Arg.Any<GetBankByIdQuery>(), TestContext.Current.CancellationToken)
            .Returns(new BankByIdDto(id, "Bank", "ABCDEFGH", 2, Guid.NewGuid(), creator, createdOn, Guid.NewGuid(), updater, updatedOn));
        var controller = Attach(new BankController(sender, localizer, Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(id));
        var model = Assert.IsType<BankFormModel>(result.Model);

        Assert.Equal("_BankPartial", result.ViewName);
        Assert.True(Assert.IsType<bool>(controller.ViewData["Edit"]));
        Assert.Equal(id, model.Id);
        Assert.Equal("Bank", model.Name);
        Assert.Equal("ABCDEFGH", model.Bic);
        Assert.Equal(expectedCreator, model.CreatedBy);
        Assert.Equal(expectedUpdater, model.UpdatedBy);
        Assert.Equal(createdOn, model.CreatedOn);
        Assert.Equal(updatedOn, model.UpdatedOn);
        await sender.Received(1).Send(Arg.Is<GetBankByIdQuery>(x => x.Id == id), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Creator", "Updater", "Creator", "Updater")]
    [InlineData(" ", "", "System", "System")]
    public async Task BudgetCategoryGetEditPartial_MapsDto(
        string creator, string updater, string expectedCreator, string expectedUpdater)
    {
        var sender = Substitute.For<ISender>();
        var localizer = Localizer();
        localizer["Value.User.System"].Returns(new LocalizedString("Value.User.System", "System"));
        var id = Guid.NewGuid();
        sender.Send(Arg.Any<GetBudgetCategoryByIdQuery>(), TestContext.Current.CancellationToken)
            .Returns(new CategoryByIdDto(id, "Food", "Groceries", 3, Guid.NewGuid(), creator, DateTimeOffset.UtcNow, Guid.NewGuid(), updater, DateTimeOffset.UtcNow));
        var controller = Attach(new BudgetCategoryController(sender, localizer, Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(id));
        var model = Assert.IsType<BudgetCategoryFormModel>(result.Model);

        Assert.Equal("_BudgetCategoryPartial", result.ViewName);
        Assert.True(Assert.IsType<bool>(controller.ViewData["Edit"]));
        Assert.Equal(id, model.Id);
        Assert.Equal("Food", model.Name);
        Assert.Equal("Groceries", model.Description);
        Assert.Equal(3, model.BudgetsCount);
        Assert.Equal(expectedCreator, model.CreatedBy);
        Assert.Equal(expectedUpdater, model.UpdatedBy);
    }

    [Fact]
    public async Task AccountGetEditPartial_MapsAccountAndOrdersBanks()
    {
        var sender = Substitute.For<ISender>();
        var accountId = Guid.NewGuid();
        var bankId = Guid.NewGuid();
        var createdOn = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var updatedOn = createdOn.AddDays(1);
        sender.Send(Arg.Any<GetAccountByIdQuery>(), TestContext.Current.CancellationToken)
            .Returns(new AccountByIdDto(
                accountId, "Checking", false, "FR761",
                new AccountBankDto(bankId, "Beta", "BBBBBBBB"),
                Guid.NewGuid(), "Creator", createdOn,
                Guid.NewGuid(), "Updater", updatedOn));
        sender.Send(Arg.Any<GetAllBanksQuery>(), TestContext.Current.CancellationToken)
            .Returns(new[]
            {
                new BudgetManager.Application.Features.Bank.GetAll.BankDto(bankId, "Beta", "BBBBBBBB", 1),
                new BudgetManager.Application.Features.Bank.GetAll.BankDto(Guid.NewGuid(), "Alpha", "AAAAAAAA", 0)
            });
        var controller = Attach(new AccountController(sender, Localizer(), Errors()));

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(accountId));
        var model = Assert.IsType<AccountFormModel>(result.Model);

        Assert.Equal("_AccountPartial", result.ViewName);
        Assert.True(Assert.IsType<bool>(controller.ViewData["Edit"]));
        Assert.Equal(accountId, model.Id);
        Assert.Equal("Checking", model.Name);
        Assert.Equal("FR761", model.Iban);
        Assert.Equal(bankId, model.BankId);
        Assert.Equal(new[] { "Alpha", "Beta" }, model.Banks.Select(x => x.Text));
        Assert.Equal("Creator", model.CreatedBy);
        Assert.Equal(createdOn, model.CreatedOn);
        Assert.Equal("Updater", model.UpdatedBy);
        Assert.Equal(updatedOn, model.UpdatedOn);
    }

    private static IStringLocalizer<SharedResource> Localizer()
        => Substitute.For<IStringLocalizer<SharedResource>>();

    private static IBusinessErrorLocalizer Errors()
        => Substitute.For<IBusinessErrorLocalizer>();

    private static T Attach<T>(T controller) where T : Controller
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                RequestAborted = TestContext.Current.CancellationToken
            }
        };
        return controller;
    }
}
