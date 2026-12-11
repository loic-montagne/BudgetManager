using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

internal static class GuardAssert
{
    public static void Empty(string parameter, Action action)
    {
        var exception = Assert.Throws<ArgumentException>(parameter, action);
        Assert.Contains("empty", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
