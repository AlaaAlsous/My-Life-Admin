using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using Moq;
using My_Life_Admin.Ai;
using My_Life_Admin.Options;

namespace MyLife_Admin.Tests.Ai;

public class DocumentAnalyzerTests
{
    [Fact]
    public async Task Placeholder_ReturnsEmptyResult()
    {
        var analyzer = new PlaceholderDocumentAnalyzer();

        var result = await analyzer.AnalyzeAsync(1, new MemoryStream(), "doc.pdf", "application/pdf");

        Assert.NotNull(result);
        Assert.Null(result.Title);
        Assert.Null(result.Category);
        Assert.Null(result.ExpiryDate);
        Assert.Null(result.Description);
    }

    [Fact]
    public void DocumentIntelligenceDocumentAnalyzer_CanBeCreatedFromValidSettings()
    {
        var analyzer = new DocumentIntelligenceDocumentAnalyzer(
            Options.Create(ConfiguredDi()),
            Options.Create(ConfiguredAi()),
            Mock.Of<IAiQuota>());

        Assert.NotNull(analyzer);
    }

    [Fact]
    public void DocumentIntelligenceDocumentAnalyzer_MissingSettings_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => new DocumentIntelligenceDocumentAnalyzer(
                Options.Create(new DocumentIntelligenceOptions()),
                Options.Create(new AiOptions()),
                Mock.Of<IAiQuota>()));
    }

    [Fact]
    public void DocumentIntelligenceDocumentAnalyzer_InvalidEndpoint_Throws()
    {
        var di = ConfiguredDi();
        di.Endpoint = "not-a-url";

        Assert.Throws<InvalidOperationException>(
            () => new DocumentIntelligenceDocumentAnalyzer(
                Options.Create(di),
                Options.Create(ConfiguredAi()),
                Mock.Of<IAiQuota>()));
    }

    [Fact]
    public async Task AnalyzeAsync_LimitReached_ReadsDocumentWithoutAiAndTellsWhy()
    {
        var quota = new Mock<IAiQuota>();
        quota
            .Setup(q => q.TakeAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AiLimitException("limit"));
        var analyzer = new TextAnalyzer(ConfiguredAi(), quota.Object);

        var result = await analyzer.AnalyzeAsync(1, new MemoryStream([1]), "doc.pdf", "application/pdf");

        Assert.Equal("limit", result.Notice);
        Assert.Equal("Policy", result.Title);
        Assert.Equal(new DateTime(2030, 1, 13), result.ExpiryDate);
        Assert.NotNull(result.ExtractedText);
    }

    [Theory]
    [InlineData("Valid until 2030-01-13", "2030-01-13")]
    [InlineData("Valid until 2030-01-31.", "2030-01-31")]
    [InlineData("Valid until 2030/12/05", "2030-12-05")]
    [InlineData("Valid until 2030.1.9", "2030-01-09")]
    [InlineData("Number 2030-01-135", null)]
    public async Task AnalyzeAsync_WithoutAi_FindsTheWholeDate(string text, string? expected)
    {
        var analyzer = new TextAnalyzer(new AiOptions(), Mock.Of<IAiQuota>(), text);

        var result = await analyzer.AnalyzeAsync(1, new MemoryStream([1]), "doc.pdf", "application/pdf");

        Assert.Equal(expected, result.ExpiryDate?.ToString("yyyy-MM-dd"));
    }

    [Fact]
    public async Task AnalyzeAsync_AiServiceReturns429_AsksOnceAndTellsWhy()
    {
        using var server = new BusyServer();
        var ai = ConfiguredAi();
        ai.Endpoint = server.Url;
        var analyzer = new TextAnalyzer(ai, Mock.Of<IAiQuota>());

        var result = await analyzer.AnalyzeAsync(1, new MemoryStream([1]), "doc.pdf", "application/pdf");

        Assert.Equal(AiLimitException.ProviderBusyMessage, result.Notice);
        Assert.Equal("Policy", result.Title);
        Assert.Equal(1, server.Requests);
    }

    private sealed class TextAnalyzer(
        AiOptions ai, IAiQuota quota, string text = "Policy\nValid until 2030-01-13")
        : DocumentAnalyzer(Options.Create(ai), quota)
    {
        protected override Task<string?> ExtractTextAsync(
            byte[] bytes, string fileName, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(text);
    }

    private sealed class BusyServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private int _requests;

        public BusyServer()
        {
            using (var probe = new TcpListener(IPAddress.Loopback, 0))
            {
                probe.Start();
                Url = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/";
            }

            _listener.Prefixes.Add(Url);
            _listener.Start();
            _ = AnswerAsync();
        }

        public string Url { get; }
        public int Requests => _requests;

        public void Dispose() => _listener.Close();

        private async Task AnswerAsync()
        {
            while (_listener.IsListening)
            {
                try
                {
                    var context = await _listener.GetContextAsync();
                    Interlocked.Increment(ref _requests);
                    context.Response.StatusCode = 429;
                    context.Response.Close();
                }
                catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
                {
                    return;
                }
            }
        }
    }

    private static DocumentIntelligenceOptions ConfiguredDi() => new()
    {
        Endpoint = "https://example.cognitiveservices.azure.com/",
        ApiKey = "test-key"
    };

    private static AiOptions ConfiguredAi() => new()
    {
        Endpoint = "https://example.openai.azure.com/",
        ApiKey = "test-key",
        Deployment = "test-deployment"
    };
}
