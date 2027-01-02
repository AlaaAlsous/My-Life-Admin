using System.Diagnostics;
using System.Text;
using My_Life_Admin.Prices;

namespace MyLife_Admin.Tests.Prices;

public class ProductPageTests
{
    private const string Url = "https://shop.example/se/mixer-1?variant=2&utm_source=mail";

    [Theory]
    [InlineData("""{"@type":"Product","name":"Mixer","offers":{"price":"490","priceCurrency":"SEK"}}""")]
    [InlineData("""{"@graph":[{"@type":"WebPage"},{"@type":"Product","name":"Mixer","offers":{"@id":"#o"}},{"@id":"#o","price":490.0,"priceCurrency":"sek"}]}""")]
    [InlineData("""[{"@type":"Product","name":"Mixer","offers":[{"price":"1 200,00","priceCurrency":"SEK"},{"price":490,"priceCurrency":"SEK"}]}]""")]
    [InlineData("""{"@type":"Product","name":"Mixer","offers":{"@type":"AggregateOffer","lowPrice":490,"highPrice":900,"priceCurrency":"SEK"}}""")]
    [InlineData("""{"@type":"Product","name":"Mixer","offers":{"@type":"AggregateOffer","priceCurrency":"SEK","offers":[{"price":490}]}}""")]
    [InlineData("""{"@type":"Product","name":"Mixer","offers":{"priceSpecification":[{"priceType":"https://schema.org/StrikethroughPrice","price":700},{"price":49,"referenceQuantity":{"value":1}},{"price":490,"priceCurrency":"SEK"}]}}""")]
    [InlineData("""{"@type":"ProductGroup","name":"Mixers","hasVariant":[{"name":"Red","url":"/se/mixer-1?variant=1","offers":{"price":300,"priceCurrency":"SEK"}},{"name":"Mixer","url":"/se/mixer-1?variant=2","offers":{"price":490,"priceCurrency":"SEK"}}]}""")]
    [InlineData("""{"@type":"Product","name":"Mixer","offers":[{"url":"https://shop.example/se/mixer-1?variant=1","price":300,"priceCurrency":"SEK"},{"url":"https://shop.example/se/mixer-1?variant=2","price":490,"priceCurrency":"SEK"}]}""")]
    [InlineData("""{"@type":"Product","name":"Mixer","isRelatedTo":{"name":"Bowl","offers":{"price":5}},"offers":{"price":490,"priceCurrency":"SEK"},}""")]
    [InlineData("{\"@type\":\"Product\",\"description\":\"Two\nlines\",\"name\":\"Mixer\",\"offers\":{\"price\":490,\"priceCurrency\":\"SEK\"}}")]
    public async Task ReadPriceAsync_JsonLd_FindsThePriceToPay(string json)
    {
        var reading = await ReadAsync($"<script type=\"application/ld+json\">{json}</script>");

        Assert.Equal(new PriceReading("Mixer", 490m, "SEK"), reading);
    }

    [Fact]
    public async Task ReadPriceAsync_SeveralProducts_PicksTheOneOfThePage()
    {
        var reading = await ReadAsync("""
            <script type="application/ld+json">{"name":"Bowl","url":"/se/bowl","offers":{"price":5}}</script>
            <script type="application/ld+json">{"name":"Mixer","url":"/se/mixer-1","offers":{"price":490}}</script>
            """);

        Assert.Equal(new PriceReading("Mixer", 490m, null), reading);
    }

    [Theory]
    [InlineData("""<title> Mixer </title><meta property="product:price:amount" content="490.000000"><meta property="product:price:currency" content="SEK">""")]
    [InlineData("""<title>Mixer</title><script type="application/ld+json">{broken</script><meta property="og:price:amount" content="490,00"><meta property="og:price:currency" content="SEK">""")]
    [InlineData("""<div itemscope itemtype="http://schema.org/Product"><h1 itemprop="name">Mixer</h1><span itemprop="price" content="490">490:-</span><meta itemprop="priceCurrency" content="SEK"></div>""")]
    [InlineData("""<title>Mixer</title><meta property="product:price:amount" content="700"><meta property="product:sale_price:amount" content="490"><meta property="product:sale_price:currency" content="SEK">""")]
    public async Task ReadPriceAsync_NoJsonLd_UsesOtherMarkup(string html)
    {
        Assert.Equal(new PriceReading("Mixer", 490m, "SEK"), await ReadAsync(html));
    }

    [Theory]
    [InlineData("<span itemprop='price'>1.299 kr</span>", 1299)]
    [InlineData("<span itemprop='price' content='1.299'>1,30 kr</span>", 1.3)]
    public async Task ReadPriceAsync_Microdata_TellsTextFromData(string price, decimal expected)
    {
        Assert.Equal(expected, (await ReadAsync($"<div itemtype='https://schema.org/Product'>{price}</div>"))?.Price);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<p>490 kr</p>")]
    [InlineData("""<script type="application/ld+json">{"name":"Mixer","offers":{"price":0}}</script>""")]
    [InlineData("""<script type="application/ld+json">{"name":"Mixer","offers":{"price":"Call us"}}</script>""")]
    [InlineData("""<script type="application/ld+json">{"itemListElement":[{"name":"Bowl","offers":{"price":5}}]}</script>""")]
    [InlineData("""<script type="application/ld+json">{"offers":{"@id":"a"},"x":{"@id":"a","offers":{"@id":"a"}}}</script>""")]
    [InlineData("""<script type="application/ld+json">"text"</script><script type="application/ld+json">{"offers":null,"hasVariant":[1]}</script>""")]
    public async Task ReadPriceAsync_NoPrice_ReturnsNull(string html)
    {
        Assert.Null(await ReadAsync(html));
    }

    [Theory]
    [InlineData("Kaffe &amp; te\\n  5\\u00e5 \\ud83d\\ude00", "Kaffe & te 5å 😀")]
    [InlineData("\\ud83d", "shop.example")]
    public async Task ReadPriceAsync_OddName_GivesACleanTitle(string name, string expected)
    {
        var reading = await ReadAsync($$"""<script type="application/ld+json">{"name":"{{name}}","offers":{"price":5} }</script>""");

        Assert.Equal(expected, reading?.Title);
    }

    [Fact]
    public async Task ReadPriceAsync_LongName_IsCut()
    {
        var reading = await ReadAsync($$"""<script type="application/ld+json">{"name":"{{new string('a', 5000)}}","offers":{"price":5} }</script>""");

        Assert.Equal(ProductPage.MaxTitleLength, reading?.Title.Length);
    }

    [Fact]
    public async Task ReadPriceAsync_OtherCharset_IsRespected()
    {
        var html = Encoding.Latin1.GetBytes("<title>Hörlurar</title><meta property='og:price:amount' content='5'>");

        var reading = await ProductPage.ReadPriceAsync(new MemoryStream(html), "iso-8859-1", new Uri(Url), default);

        Assert.Equal("Hörlurar", reading?.Title);
    }

    [Theory]
    [InlineData("<div>")]
    [InlineData("<b><p>")]
    [InlineData("<svg>")]
    public async Task ReadPriceAsync_HostilePage_DoesNotCrashOrHang(string tag)
    {
        var watch = Stopwatch.StartNew();

        await ReadAsync(string.Concat(Enumerable.Repeat(tag, 4 * 1024 * 1024 / tag.Length)));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
    }

    private static Task<PriceReading?> ReadAsync(string html) =>
        ProductPage.ReadPriceAsync(new MemoryStream(Encoding.UTF8.GetBytes(html)), "utf-8", new Uri(Url), default);
}
