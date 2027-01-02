using System.Globalization;
using My_Life_Admin.Prices;

namespace MyLife_Admin.Tests.Prices;

public class PriceTextTests
{
    [Theory]
    [InlineData("699", "699")]
    [InlineData("139.900000000", "139.90")]
    [InlineData("139,90 kr", "139.90")]
    [InlineData("1 299:-", "1299")]
    [InlineData("1.299,50", "1299.50")]
    [InlineData("1,299.50", "1299.50")]
    [InlineData("1,299", "1299")]
    [InlineData("1,299,000", "1299000")]
    [InlineData("1.299.000", "1299000")]
    [InlineData("SEK 49.", "49")]
    public void Parse_Price_ReadsTheNumber(string text, string expected)
    {
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), PriceText.Parse(text));
    }

    [Theory]
    [InlineData("1.299 kr", "1299")]
    [InlineData("1.299,-", "1299")]
    [InlineData("12.99", "12.99")]
    [InlineData("0.999", "1")]
    public void Parse_VisibleText_ReadsADotAsThousands(string text, string expected)
    {
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), PriceText.Parse(text, isVisibleText: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.00")]
    [InlineData("-5")]
    [InlineData("free")]
    [InlineData(",")]
    [InlineData("99999999999999999999999999999999999999")]
    public void Parse_NoPrice_ReturnsNull(string? text)
    {
        Assert.Null(PriceText.Parse(text));
    }

    [Theory]
    [InlineData("1299", "SEK", "1,299 SEK")]
    [InlineData("1299.5", "SEK", "1,299.50 SEK")]
    [InlineData("5", null, "5")]
    public void Format_ShowsDecimalsOnlyWhenNeeded(string price, string? currency, string expected)
    {
        Assert.Equal(expected, PriceText.Format(decimal.Parse(price, CultureInfo.InvariantCulture), currency));
    }
}
