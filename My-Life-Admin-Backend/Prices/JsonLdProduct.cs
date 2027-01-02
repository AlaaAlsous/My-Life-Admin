using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace My_Life_Admin.Prices;

// A product with a price in schema.org JSON-LD.
public sealed class JsonLdProduct
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    // Lists and related products are about something else than the page itself.
    private static readonly HashSet<string> NotThisProduct =
    [
        "isRelatedTo", "isSimilarTo", "isAccessoryOrSparePartFor", "isConsumableFor",
        "itemListElement", "review", "offers", "hasVariant"
    ];

    // Prices that the customer does not pay today.
    private static readonly string[] OtherPriceTypes = ["ListPrice", "Strikethrough", "SRP", "MSRP", "MinimumAdvertised"];

    private readonly JsonElement _product;
    private readonly Dictionary<string, JsonElement> _nodesById;

    private JsonLdProduct(JsonElement product, Dictionary<string, JsonElement> nodesById)
    {
        _product = product;
        _nodesById = nodesById;
    }

    public static List<JsonLdProduct> ReadAll(string json)
    {
        JsonElement root;
        try
        {
            // Many shops have line breaks inside texts, which is not allowed in JSON.
            root = JsonSerializer.Deserialize<JsonElement>(
                string.Concat(json.Select(c => char.IsControl(c) ? ' ' : c)), JsonOptions);
        }
        catch (JsonException)
        {
            return [];
        }

        var nodesById = new Dictionary<string, JsonElement>();
        CollectIds(root, nodesById);

        var products = new List<JsonLdProduct>();
        CollectProducts(root, nodesById, products);
        return products;
    }

    public bool IsAt(Uri url) => IsAt(_product, url);

    public FoundPrice? FindPrice(Uri url)
    {
        var name = Text(_product, "name");

        if (FindOfferPrice(_product, url) is { } own)
        {
            return own with { Name = name };
        }

        var variants = List(_product, "hasVariant").ToList();
        var variant =
            Lowest(variants.Where(v => IsAt(v, url)).Select(v => WithName(v, url))) ??
            Lowest(variants.Select(v => WithName(v, url)));

        return variant is { } found ? found with { Name = found.Name ?? name } : null;
    }

    private FoundPrice? WithName(JsonElement product, Uri url) =>
        FindOfferPrice(product, url) is { } price ? price with { Name = Text(product, "name") } : null;

    private FoundPrice? FindOfferPrice(JsonElement product, Uri url, bool isOffer = false)
    {
        var offers = List(product, "offers").ToList();

        return Lowest(offers.Where(o => IsAt(o, url)).Select(o => ReadOffer(o, url, isOffer))) ??
            Lowest(offers.Select(o => ReadOffer(o, url, isOffer)));
    }

    private FoundPrice? ReadOffer(JsonElement offer, Uri url, bool isNested)
    {
        var currency = Text(offer, "priceCurrency");

        if ((Price(offer, "lowPrice") ?? Price(offer, "price")) is { } price)
        {
            return new FoundPrice(null, price, currency ?? SpecificationsOf(offer).Select(s => Text(s, "priceCurrency")).FirstOrDefault());
        }

        foreach (var specification in SpecificationsOf(offer))
        {
            if (Price(specification, "price") is { } specified)
            {
                return new FoundPrice(null, specified, Text(specification, "priceCurrency") ?? currency);
            }
        }

        // Only one level, because offers can refer to each other in a circle.
        var nested = isNested ? null : FindOfferPrice(offer, url, isOffer: true);
        return nested is { } found ? found with { Currency = found.Currency ?? currency } : null;
    }

    private IEnumerable<JsonElement> SpecificationsOf(JsonElement offer) =>
        List(offer, "priceSpecification").Where(s =>
            !s.TryGetProperty("referenceQuantity", out _) &&
            !s.TryGetProperty("validForMemberTier", out _) &&
            !OtherPriceTypes.Any(type => Text(s, "priceType")?.Contains(type, StringComparison.OrdinalIgnoreCase) == true));

    private static FoundPrice? Lowest(IEnumerable<FoundPrice?> prices) =>
        prices.Where(p => p is not null).OrderBy(p => p!.Value.Price).FirstOrDefault();

    private static decimal? Price(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetDecimal(out var number) ? PriceText.Accept(number) : null,
            JsonValueKind.String => PriceText.Parse(Text(value)),
            _ => null
        };
    }

    private static bool IsAt(JsonElement element, Uri url)
    {
        if (Text(element, "url") is not { } text || !Uri.TryCreate(url, text, out var address) || !address.IsAbsoluteUri)
        {
            return false;
        }

        var query = QueryHelpers.ParseQuery(url.Query);

        return string.Equals(
                address.AbsolutePath.TrimEnd('/'), url.AbsolutePath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) &&
            QueryHelpers.ParseQuery(address.Query).All(p => query.TryGetValue(p.Key, out var value) && value == p.Value);
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? Text(value) : null;

    private static string? Text(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0)
        {
            value = value[0];
        }

        try
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (InvalidOperationException)
        {
            // Half an emoji.
            return null;
        }
    }

    private IEnumerable<JsonElement> List(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return [];
        }

        var items = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToArray() : [value];

        return items.Where(i => i.ValueKind == JsonValueKind.Object).Select(Resolve);
    }

    private JsonElement Resolve(JsonElement element) =>
        element.EnumerateObject().Count() == 1 &&
        Text(element, "@id") is { } id &&
        _nodesById.TryGetValue(id, out var node)
            ? node
            : element;

    private static void CollectIds(JsonElement element, Dictionary<string, JsonElement> nodesById)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.EnumerateObject().Count() > 1 &&
            Text(element, "@id") is { } id)
        {
            nodesById.TryAdd(id, element);
        }

        foreach (var child in Children(element))
        {
            CollectIds(child.Value, nodesById);
        }
    }

    private static void CollectProducts(
        JsonElement element,
        Dictionary<string, JsonElement> nodesById,
        List<JsonLdProduct> products)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            (element.TryGetProperty("offers", out _) || element.TryGetProperty("hasVariant", out _)))
        {
            products.Add(new JsonLdProduct(element, nodesById));
        }

        foreach (var child in Children(element).Where(c => c.Name is null || !NotThisProduct.Contains(c.Name)))
        {
            CollectProducts(child.Value, nodesById, products);
        }
    }

    private static IEnumerable<(string? Name, JsonElement Value)> Children(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Select(p => ((string?)p.Name, p.Value)),
        JsonValueKind.Array => element.EnumerateArray().Select(i => ((string?)null, i)),
        _ => []
    };
}
