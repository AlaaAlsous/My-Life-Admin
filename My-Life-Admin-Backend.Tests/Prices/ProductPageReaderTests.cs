using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using My_Life_Admin.Prices;

namespace MyLife_Admin.Tests.Prices;

public sealed class ProductPageReaderTests : IDisposable
{
    private const string Page = "<title>Mixer</title><meta property='og:price:amount' content='490'>";

    private readonly HttpListener _shop = new();
    private readonly string _address;
    private int _requests;

    public ProductPageReaderTests()
    {
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();
            _address = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        }

        _shop.Prefixes.Add(_address);
        _shop.Start();
        _ = ServeAsync();
    }

    public void Dispose() => _shop.Close();

    [Theory]
    [InlineData("ok")]
    [InlineData("gzip")]
    [InlineData("redirect")]
    [InlineData("odd-charset")]
    public async Task ReadAsync_Page_ReadsThePrice(string path)
    {
        Assert.Equal(new PriceReading("Mixer", 490m, null, IsRedirected: path == "redirect"), await CreateReader(allowLocal: true).ReadAsync(_address + path, default));
    }

    [Theory]
    [InlineData("403", ProductPageReader.BlockedError)]
    [InlineData("429", ProductPageReader.BlockedError)]
    [InlineData("404", ProductPageReader.NotFoundError)]
    [InlineData("500", ProductPageReader.UnreachableError)]
    [InlineData("loop", ProductPageReader.UnreachableError)]
    [InlineData("file", ProductPageReader.UnreachableError)]
    [InlineData("bomb", ProductPageReader.UnreachableError)]
    [InlineData("slow", ProductPageReader.UnreachableError)]
    [InlineData("empty", ProductPageReader.NoPriceError)]
    public async Task ReadAsync_NoPrice_ExplainsWhy(string path, string expected)
    {
        var reader = CreateReader(allowLocal: true, timeout: path == "slow" ? TimeSpan.FromSeconds(1) : null);

        var error = await Assert.ThrowsAsync<PriceReadException>(() => reader.ReadAsync(_address + path, default));

        Assert.Equal(expected, error.Message);
    }

    [Fact]
    public async Task ReadAsync_AddressOnTheServerItself_IsNeverOpened()
    {
        var reader = CreateReader(allowLocal: false);

        foreach (var address in new[] { _address, _address.Replace("127.0.0.1", "localhost"), "http://127.0.0.1/", "http://[::1]/", "http://2130706433/" })
        {
            await Assert.ThrowsAsync<PriceReadException>(() => reader.ReadAsync(address, default));
        }

        Assert.Equal(0, _requests);
    }

    [Fact]
    public async Task ReadAsync_Cancelled_IsNotReportedAsAFaultOfTheShop()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateReader(allowLocal: true).ReadAsync(_address + "slow", cancellation.Token));
    }

    private static ProductPageReader CreateReader(bool allowLocal, TimeSpan? timeout = null)
    {
        var client = new HttpClient(PublicAddress.CreateHandler(allowLocal));
        ProductPageReader.Configure(client);
        client.Timeout = timeout ?? client.Timeout;
        return new ProductPageReader(client);
    }

    private async Task ServeAsync()
    {
        while (_shop.IsListening)
        {
            try
            {
                var context = await _shop.GetContextAsync();
                Interlocked.Increment(ref _requests);
                _ = AnswerAsync(context.Request.Url!.AbsolutePath.Trim('/'), context.Response);
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private static async Task AnswerAsync(string path, HttpListenerResponse response)
    {
        try
        {
            var body = Encoding.UTF8.GetBytes(path == "empty" ? "" : Page);

            switch (path)
            {
                case "slow":
                    await Task.Delay(TimeSpan.FromSeconds(5));
                    break;
                case "redirect":
                    response.Redirect("/ok");
                    break;
                case "loop":
                    response.Redirect("/loop");
                    break;
                case "file":
                    response.Redirect("file:///etc/passwd");
                    break;
                case "odd-charset":
                    response.ContentType = "text/html; charset=nonsense";
                    break;
                case "gzip":
                    body = Zip(body);
                    response.AddHeader("Content-Encoding", "gzip");
                    break;
                case "bomb":
                    body = Zip(new byte[50 * 1024 * 1024]);
                    response.AddHeader("Content-Encoding", "gzip");
                    break;
                default:
                    response.StatusCode = int.TryParse(path, out var status) ? status : 200;
                    break;
            }

            await response.OutputStream.WriteAsync(body);
            response.Close();
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
        {
            // The reader hung up.
        }
    }

    private static byte[] Zip(byte[] content)
    {
        using var result = new MemoryStream();
        using (var zip = new GZipStream(result, CompressionLevel.Fastest))
        {
            zip.Write(content);
        }

        return result.ToArray();
    }
}
