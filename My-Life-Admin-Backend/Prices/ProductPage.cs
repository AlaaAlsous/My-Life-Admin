using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using My_Life_Admin.Services;

namespace My_Life_Admin.Prices;

// Reads the price that shops publish for search engines: schema.org data first, then meta tags.
public static partial class ProductPage
{
    public const int MaxTitleLength = 200;

    public static async Task<PriceReading?> ReadPriceAsync(
        Stream html,
        string? charset,
        Uri url,
        CancellationToken cancellationToken)
    {
        using var context = BrowsingContext.New(Configuration.Default);
        using var document = await context.OpenAsync(
            response =>
            {
                response.Content(html).Address(url);
                if (!string.IsNullOrWhiteSpace(charset))
                {
                    response.Header("Content-Type", $"text/html; charset={charset.Trim('"')}");
                }
            },
            cancellationToken);

        var found = ReadJsonLd(document, url) ?? ReadMetaTags(document) ?? ReadMicrodata(document);
        if (found is not { } product)
        {
            return null;
        }

        var title = CleanTitle(product.Name) ?? CleanTitle(Meta(document, "og:title")) ?? CleanTitle(document.Title);

        return new PriceReading(title ?? url.Host, product.Price, CleanCurrency(product.Currency));
    }

    private static FoundPrice? ReadJsonLd(IDocument document, Uri url)
    {
        var products = new List<JsonLdProduct>();

        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json' i]"))
        {
            products.AddRange(JsonLdProduct.ReadAll(script.TextContent));
        }

        // A page can also describe other products. The one with the address of the page is the right one.
        return products
            .OrderByDescending(p => p.IsAt(url))
            .Select(p => p.FindPrice(url))
            .FirstOrDefault(p => p is not null);
    }

    private static FoundPrice? ReadMetaTags(IDocument document)
    {
        foreach (var prefix in new[] { "product:sale_price", "product:price", "og:price" })
        {
            if (PriceText.Parse(Meta(document, $"{prefix}:amount")) is { } price)
            {
                return new FoundPrice(null, price, Meta(document, $"{prefix}:currency"));
            }
        }

        return null;
    }

    private static FoundPrice? ReadMicrodata(IDocument document)
    {
        var product = document.QuerySelector("[itemtype*='schema.org/Product' i]");
        if (product?.QuerySelector("[itemprop~='price'], [itemprop~='lowPrice']") is not { } element ||
            PriceText.Parse(Content(element), isVisibleText: !element.HasAttribute("content")) is not { } price)
        {
            return null;
        }

        return new FoundPrice(
            Content(product.QuerySelector("[itemprop~='name']")),
            price,
            Content(product.QuerySelector("[itemprop~='priceCurrency']")));
    }

    private static string? Meta(IDocument document, string name) =>
        document.QuerySelector($"meta[property='{name}' i], meta[name='{name}' i]")?.GetAttribute("content");

    private static string? Content(IElement? element) =>
        element?.GetAttribute("content") ?? element?.TextContent;

    private static string? CleanTitle(string? title)
    {
        if (title is null)
        {
            return null;
        }

        // Names in JSON-LD are often encoded as HTML.
        var clean = WhiteSpace().Replace(System.Net.WebUtility.HtmlDecode(title), " ").Trim();
        return clean.Length == 0 ? null : TextLimit.Cut(clean, MaxTitleLength);
    }

    private static string? CleanCurrency(string? currency)
    {
        var code = currency?.Trim().ToUpperInvariant();
        return code is { Length: 3 } && code.All(char.IsAsciiLetterUpper) ? code : null;
    }

    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex WhiteSpace();
}
