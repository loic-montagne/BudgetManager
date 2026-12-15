using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class PasswordGeneratorTests
{
    [Fact]
    public void Generate_WhenAllClassesAreRequired_DoesNotLeaveThemInAFixedOrder()
    {
        using var users = IdentityManagerSubstitute.Create();
        users.Options.Password = new PasswordOptions
        {
            RequiredLength = 4,
            RequiredUniqueChars = 4,
            RequireLowercase = true,
            RequireUppercase = true,
            RequireDigit = true,
            RequireNonAlphanumeric = true
        };
        var generator = new PasswordGenerator(users);

        var lowercasePositions = Enumerable.Range(0, 24)
            .Select(_ => generator.Generate(4).IndexOfAny("abcdefghijklmnopqrstuvwxyz".ToCharArray()))
            .Distinct();

        Assert.True(lowercasePositions.Count() > 1);
    }

    [Theory]
    [InlineData("lowercase")]
    [InlineData("uppercase")]
    [InlineData("digit")]
    [InlineData("symbol")]
    public void Generate_WithOneRequiredCharacterClass_UsesThatClassAtTheMinimumLength(string characterClass)
    {
        using var users = IdentityManagerSubstitute.Create();
        users.Options.Password = new PasswordOptions
        {
            RequiredLength = 1,
            RequiredUniqueChars = 1,
            RequireLowercase = characterClass == "lowercase",
            RequireUppercase = characterClass == "uppercase",
            RequireDigit = characterClass == "digit",
            RequireNonAlphanumeric = characterClass == "symbol"
        };
        var generator = new PasswordGenerator(users);
        Func<char, bool> matchesRequiredClass = characterClass switch
        {
            "lowercase" => char.IsLower,
            "uppercase" => char.IsUpper,
            "digit" => char.IsDigit,
            "symbol" => character => !char.IsLetterOrDigit(character),
            _ => throw new ArgumentOutOfRangeException(nameof(characterClass))
        };

        // A generator that falls back to the full alphabet can satisfy a single draw by chance.
        for (var sample = 0; sample < 24; sample++)
        {
            var character = Assert.Single(generator.Generate(1));
            Assert.True(matchesRequiredClass(character));
        }
    }
}
