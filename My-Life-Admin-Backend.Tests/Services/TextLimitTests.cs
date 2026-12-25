using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public class TextLimitTests
{
    [Theory]
    [InlineData("abc", 3, "abc")]
    [InlineData("abcd", 3, "abc")]
    [InlineData("ab😀", 3, "ab")]
    [InlineData("ab😀", 4, "ab😀")]
    public void Cut_ReturnsValidTextWithinLimit(string value, int maxLength, string expected)
    {
        Assert.Equal(expected, TextLimit.Cut(value, maxLength));
    }
}
