using BudgetManager.Application.Common;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Extensions;
using FluentValidation;
using FluentValidation.Results;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class RequestErrorTests
{
    [Fact]
    public void BadRequest_WithoutValidationFailures_ExposesEmptyCollection()
    {
        var cause = new FormatException();

        Assert.Empty(new BadRequestException("Invalid input").ValidationErrors);
        var wrapped = new BadRequestException("Invalid input", cause);
        Assert.Empty(wrapped.ValidationErrors);
        Assert.Same(cause, wrapped.InnerException);
    }

    [Fact]
    public void BadRequest_PreservesFailuresAndUnderlyingCause()
    {
        var cause = new FormatException();
        var error = new ValidationError("Name", "Name required", "Required");

        var exception = new BadRequestException("Invalid input", [error], cause);

        Assert.Equal(error, Assert.Single(exception.ValidationErrors));
        Assert.Same(cause, exception.InnerException);
    }

    [Fact]
    public void Validation_AcceptsSuccessAndAbsentFailures()
    {
        BadRequestException.ThrowIfResultIsNotValid(new Result<string>("ok", []), "Name");
        BadRequestException.ThrowIfResultIsNotValid(null);
        BadRequestException.ThrowIfResultIsNotValid([]);
    }

    [Fact]
    public void InvalidResult_AssignsEveryErrorToRequestedField()
    {
        var result = new Result<string>("", [("Length", "Too short"), ("Format", "Invalid format")]);

        var error = Assert.Throws<BadRequestException>(() =>
            BadRequestException.ThrowIfResultIsNotValid(result, "Password"));

        Assert.Contains("invalid", error.Message);
        Assert.Equal([new ValidationError("Password", "Too short", "Length"),
            new ValidationError("Password", "Invalid format", "Format")], error.ValidationErrors);
    }

    [Fact]
    public void InvalidRequest_PreservesFieldAndErrorCode()
    {
        var failure = new ValidationFailure("Name", "Missing name") { ErrorCode = "Required" };

        var error = Assert.Throws<BadRequestException>(() =>
            BadRequestException.ThrowIfResultIsNotValid([failure]));

        Assert.Contains("invalid", error.Message);
        Assert.Equal(new ValidationError("Name", "Missing name", "Required"), Assert.Single(error.ValidationErrors));
    }

    [Fact]
    public void ForbiddenAccess_ReportsTheSingleRequiredRoleAndUser()
    {
        var user = new TestCurrentUser(roles: ["Reader"]);

        var error = Assert.Throws<ForbiddenAccessException>(() =>
            ForbiddenAccessException.ThrowIfForbiddenAccess(user, "Editor"));

        Assert.Contains("Editor role", error.Message);
        Assert.Contains(user.RequiredUserId.ToString(), error.Message);
        Assert.Contains(user.UserName!, error.Message);
    }

    [Fact]
    public void Access_IsGrantedWhenOnlySecondRoleMatches()
        => ForbiddenAccessException.ThrowIfForbiddenAccess(new TestCurrentUser(roles: ["Reader"]), "Editor", "Reader");

    [Fact]
    public void UnauthenticatedError_IdentifiesAffectedUser()
    {
        var user = new TestCurrentUser(authenticated: false);
        var error = new UnauthenticatedException(user);

        Assert.Contains(user.RequiredUserId.ToString(), error.Message);
        Assert.Contains(user.UserName!, error.Message);
        Assert.Contains("not authenticated", error.Message);
    }

    [Fact]
    public void BudgetTransitions_ExplainWhyTheRequestedStateCannotBeApplied()
    {
        Assert.Contains("already locked", BudgetLockableStatus.AlreadyLocked.GetBudgetLockableStatusError().message);
        Assert.Contains("already unlocked", BudgetUnlockableStatus.AlreadyUnlocked.GetBudgetUnlockableStatusError().message);
        Assert.StartsWith("Current user", BudgetLockableStatus.NotAuthorized.GetBudgetLockableStatusError().message);
        Assert.StartsWith("Current user", BudgetUnlockableStatus.NotAuthorized.GetBudgetUnlockableStatusError().message);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, true, ErrorCodes.BudgetIsLocked, "locked")]
    [InlineData(BudgetEditableStatus.NotAuthorized, false, ErrorCodes.BudgetPermissionInvalid, "User does not")]
    public void EditFailure_IsAttachedToBudgetField(BudgetEditableStatus status, bool currentUser, string code, string detail)
    {
        var validator = new InlineValidator<BudgetRequest>();
        validator.RuleFor(request => request.BudgetId).Custom((_, context) =>
            status.GetBudgetEditableStatusError(context, currentUser));

        var failure = Assert.Single(validator.Validate(new BudgetRequest(Guid.NewGuid())).Errors);

        Assert.Equal("BudgetId", failure.PropertyName);
        Assert.Equal(code, failure.ErrorCode);
        Assert.Contains(detail, failure.ErrorMessage);
    }

    private sealed record BudgetRequest(Guid BudgetId);

    [Fact]
    public void EditableBudget_DoesNotProduceAValidationFailure()
    {
        var validator = new InlineValidator<Guid>();
        validator.RuleFor(id => id).Custom((_, context) =>
            BudgetEditableStatus.Editable.GetBudgetEditableStatusError(context));

        Assert.Equal((string.Empty, string.Empty), BudgetEditableStatus.Editable.GetBudgetEditableStatusError());
        Assert.Empty(validator.Validate(Guid.NewGuid()).Errors);
    }
}
