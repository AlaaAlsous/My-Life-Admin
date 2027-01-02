using System.Net;

namespace My_Life_Admin.Prices;

public sealed class ProductPageReader(HttpClient httpClient) : IPriceReader
{
    public const string UnreachableError = "We could not open the page. Check the link and try again.";
    public const string BlockedError =
        "This shop does not let apps read its pages. Try a link to the same product on a price comparison site, such as PriceRunner.";
    public const string NotFoundError = "The shop says that this page does not exist. Check the link.";
    public const string NoPriceError =
        "We could not find a price on the page. Use the link to one product, not to a list or a search.";

    private const int MaxPageBytes = 4 * 1024 * 1024;

    public static void Configure(HttpClient client)
    {
        client.Timeout = TimeSpan.FromSeconds(20);
        // Some shops send an empty page over HTTP/1.1.
        client.DefaultRequestVersion = HttpVersion.Version20;
        client.MaxResponseContentBufferSize = MaxPageBytes;
        client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (compatible; PriceWatch/1.0)");
        client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml");
        client.DefaultRequestHeaders.Add("Accept-Language", "sv-SE,sv;q=0.9,en;q=0.8");
    }

    public async Task<PriceReading> ReadAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new PriceReadException(ToError(response.StatusCode));
            }

            await using var page = await response.Content.ReadAsStreamAsync(cancellationToken);
            var address = new Uri(url);
            var finalAddress = response.RequestMessage?.RequestUri ?? address;

            var reading = await ProductPage.ReadPriceAsync(
                    page,
                    response.Content.Headers.ContentType?.CharSet,
                    finalAddress,
                    cancellationToken)
                ?? throw new PriceReadException(NoPriceError);

            return reading with { IsRedirected = finalAddress != address };
        }
        catch (Exception ex) when (
            ex is HttpRequestException or IOException or UriFormatException ||
            (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new PriceReadException(UnreachableError, ex);
        }
    }

    private static string ToError(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound or HttpStatusCode.Gone => NotFoundError,
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests => BlockedError,
        _ => UnreachableError
    };
}
