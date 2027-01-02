using System.Globalization;

namespace My_Life_Admin.Prices;

public static class PriceText
{
    private const decimal MaxPrice = 1_000_000_000_000m;

    public static decimal? Parse(string? text, bool isVisibleText = false)
    {
        if (text is null)
        {
            return null;
        }

        var digits = string.Concat(text.Where(c => char.IsAsciiDigit(c) || c is '.' or ',')).Trim('.', ',');
        if (digits.Length == 0 || text.TrimStart().StartsWith('-'))
        {
            return null;
        }

        var separator = FindDecimalSeparator(digits, isVisibleText);
        var number = string.Concat(digits.Where((c, i) => char.IsAsciiDigit(c) || i == separator)).Replace(',', '.');

        return decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price)
            ? Accept(price)
            : null;
    }

    // Shops use 0 for a product without a price, such as one that is sold out.
    public static decimal? Accept(decimal price)
    {
        var rounded = Math.Round(price, 2, MidpointRounding.AwayFromZero);
        return rounded is > 0 and < MaxPrice ? rounded : null;
    }

    public static string Format(decimal price, string? currency) =>
        $"{price.ToString(price == Math.Truncate(price) ? "N0" : "N2", CultureInfo.InvariantCulture)} {currency}".TrimEnd();

    private static int FindDecimalSeparator(string digits, bool isVisibleText)
    {
        var last = digits.LastIndexOfAny(['.', ',']);
        if (last < 0)
        {
            return -1;
        }

        var hasBoth = digits.Contains('.') && digits.Contains(',');
        if (hasBoth)
        {
            return last;
        }

        if (digits.IndexOf(digits[last]) != last)
        {
            return -1;
        }

        // 1,299 is a large number. So is 1.299 in a text for people, but data for search engines uses a dot for decimals.
        var canBeThousands = digits.Length - last - 1 == 3 && digits[0] != '0';
        return canBeThousands && (digits[last] == ',' || isVisibleText) ? -1 : last;
    }
}
