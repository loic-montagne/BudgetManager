using System.Linq.Expressions;
using BudgetManager.Infrastructure.Extensions;
using BudgetManager.Infrastructure.Identity;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Extensions;

public sealed class QueryAndDisplayExtensionsTests
{
    [Fact]
    public void Or_MatchesEitherPredicateAndPreservesCapturedValues()
    {
        var threshold = 10;
        var specialValues = new[] { -3, -7 };
        Expression<Func<int, bool>> greaterThanThreshold = value => value > threshold;
        Expression<Func<int, bool>> matchesSpecialValue = candidate => specialValues.Any(value => value == candidate);

        var predicate = greaterThanThreshold.Or(matchesSpecialValue);
        var matches = new[] { -7, -3, -1, 0, 10, 11 }.AsQueryable().Where(predicate);

        Assert.Equal([-7, -3, 11], matches.ToArray());
    }

    [Theory]
    [InlineData(" Ada", "Lovelace ", "ada@example.test", "Ada Lovelace")]
    [InlineData(" ", "", "ada@example.test", "ada@example.test")]
    [InlineData("", " ", " ", "e4920434-326f-45ff-89d2-8e009ff24ded")]
    public void DisplayName_FallsBackFromFullNameToEmailThenId(string firstName, string lastName, string email, string expected)
    {
        var fallback = Guid.Parse("e4920434-326f-45ff-89d2-8e009ff24ded");
        var user = new ApplicationUser { FirstName = firstName, LastName = lastName, Email = email };

        Assert.Equal(expected, user.GetDisplayName(fallback));
    }

    [Fact]
    public void DisplayName_WhenUserIsMissing_UsesTheIdOnlyIfItExists()
    {
        var fallback = Guid.NewGuid();
        ApplicationUser? user = null;

        Assert.Equal(fallback.ToString(), user.GetDisplayName(fallback));
        Assert.Empty(user.GetDisplayName(Guid.Empty));
        Assert.Empty(new ApplicationUser().GetDisplayName(Guid.Empty));
    }
}
