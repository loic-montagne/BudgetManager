using BudgetManager.Web.Common;
using BudgetManager.Web.Extensions;
using Xunit;

namespace BudgetManager.Web.Tests.Extensions;

public sealed class StringExtensionsTests
{
    [Fact]
    public void ToHtml_WithMissingText_PreservesNull()
        => Assert.Null(((string?)null).ToHtml());

    [Fact]
    public void ToEnumerable_WithOnlySeparators_ReturnsNoSelection()
    {
        var selection = new string(Constants.SeparatorChar, 3);
        Assert.Empty(selection.ToEnumerable(int.Parse, out var none, out var all));
        Assert.False(none);
        Assert.False(all);
    }

    [Theory]
    [InlineData(null, 7, 7)]
    [InlineData("", 7, 7)]
    [InlineData(" ", 7, 7)]
    [InlineData("abc", 7, 7)]
    [InlineData("42", 7, 42)]
    public void ToInt_WithInput_ReturnsExpected(string? value, int defaultValue, int expected)
        => Assert.Equal(expected, value.ToInt(defaultValue));

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void ToHtml_WithSpecialCharactersAndLineBreaks_EncodesAndFormats(string lineBreak)
        => Assert.Equal("&lt;b&gt;&amp;&lt;/b&gt;<br/>\r\nline&nbsp;&nbsp;2", $"<b>&</b>{lineBreak}line  2".ToHtml());

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("BankController", "Bank")]
    [InlineData("ControllerBank", "ControllerBank")]
    public void ToControllerName_WithInput_ReturnsExpected(string? value, string expected)
        => Assert.Equal(expected, value.ToControllerName());

    [Fact]
    public void ToEnumerable_WithSeparatedValues_RemovesEmptyValues()
        => Assert.Equal(["a", "b"], $"a{Constants.SeparatorChar}{Constants.SeparatorChar}b".ToEnumerable());

    [Fact]
    public void ToEnumerableGeneric_WithSpecialValues_SetsFlagsAndConvertsRegularValues()
    {
        var value = $"{Constants.NoneValue}{Constants.SeparatorChar}12{Constants.SeparatorChar}{Constants.AllValue}";
        var result = value.ToEnumerable(int.Parse, out var none, out var all).ToArray();
        Assert.True(none);
        Assert.True(all);
        Assert.Equal([12], result);
    }

    [Fact]
    public void ToEnumerableGeneric_WithOnlyRegularValues_DoesNotSetSpecialFlags()
    {
        var values = $"12{Constants.SeparatorChar}34".ToEnumerable(int.Parse, out var none, out var all);

        Assert.False(none);
        Assert.False(all);
        Assert.Equal([12, 34], values);
    }

    [Fact]
    public void ToEnumerableGeneric_WithNullConverter_Throws()
        => Assert.Throws<ArgumentNullException>("converterSelector", () => "1".ToEnumerable<int>(null!, out _, out _).ToArray());
}
