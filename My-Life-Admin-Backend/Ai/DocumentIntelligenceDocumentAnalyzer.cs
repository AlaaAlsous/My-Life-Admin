using Azure;
using Azure.AI.DocumentIntelligence;
using Microsoft.Extensions.Options;
using My_Life_Admin.Options;

namespace My_Life_Admin.Ai;

public sealed class DocumentIntelligenceDocumentAnalyzer : DocumentAnalyzer
{
    private readonly DocumentIntelligenceClient _diClient;
    private readonly string _modelId;

    public DocumentIntelligenceDocumentAnalyzer(
        IOptions<DocumentIntelligenceOptions> diOptions,
        IOptions<AiOptions> aiOptions,
        IAiQuota aiQuota)
        : base(aiOptions, aiQuota)
    {
        var di = diOptions.Value;

        if (!di.IsConfigured || !Uri.TryCreate(di.Endpoint, UriKind.Absolute, out var diEndpoint))
        {
            throw new InvalidOperationException(
                "DocumentIntelligence:Endpoint (an absolute URL) and DocumentIntelligence:ApiKey are required.");
        }

        _diClient = new DocumentIntelligenceClient(diEndpoint, new AzureKeyCredential(di.ApiKey!));
        _modelId = string.IsNullOrWhiteSpace(di.ModelId) ? "prebuilt-read" : di.ModelId;
    }

    protected override async Task<string?> ExtractTextAsync(
        byte[] bytes, string fileName, CancellationToken cancellationToken)
    {
        try
        {
            var operation = await _diClient.AnalyzeDocumentAsync(
                WaitUntil.Completed, _modelId, BinaryData.FromBytes(bytes), cancellationToken);

            var result = operation.Value;

            var text = result.Content;
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text.Trim();
            }

            var lines = result.Pages.SelectMany(page => page.Lines).Select(line => line.Content);
            return string.Join("\n", lines).Trim();
        }
        catch (Exception ex) when (
            ex is RequestFailedException or HttpRequestException ||
            (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new AiServiceException("The document reading service could not be reached.", ex);
        }
    }
}
