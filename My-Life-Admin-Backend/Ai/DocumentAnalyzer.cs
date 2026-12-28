using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using My_Life_Admin.Options;
using My_Life_Admin.Services;
using OpenAI;
using OpenAI.Responses;

#pragma warning disable OPENAI001

namespace My_Life_Admin.Ai;

// A subclass reads the text; the AI then turns it into a title, a category and an expiry date.
public abstract class DocumentAnalyzer : IDocumentAnalyzer
{
    private readonly ResponsesClient? _responsesClient;
    private readonly string _deployment;
    private readonly IAiQuota _aiQuota;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly BinaryData AnalysisSchemaData = BinaryData.FromString(AnalysisJsonSchema);

    private const string AnalysisSystemPrompt = """
    - You are a meticulous document assistant.
    - You extract structured information from an uploaded document.
    - Always respond in the language of the document.
    """;

    private const string AnalysisJsonSchema = """
    {
      "type": "object",
      "additionalProperties": false,
      "properties": {
        "title": { "type": "string", "description": "Short document title" },
        "category": { "type": "string", "description": "Document category, e.g. ID, Insurance, Contract, Receipt" },
        "expiryDate": { "type": "string", "description": "ISO date (YYYY-MM-DD) or empty string" },
        "description": { "type": "string", "description": "Short summary of the key information in the document" }
      },
      "required": ["title", "category", "expiryDate", "description"]
    }
    """;

    private const int MaxExtractedTextLength = 4000;

    protected DocumentAnalyzer(IOptions<AiOptions> aiOptions, IAiQuota aiQuota)
    {
        _aiQuota = aiQuota;
        var ai = aiOptions.Value;
        _deployment = ai.Deployment ?? string.Empty;

        if (ai.IsConfigured && Uri.TryCreate(ai.Endpoint, UriKind.Absolute, out var aiEndpoint))
        {
            var responsesOptions = new ResponsesClientOptions
            {
                Endpoint = aiEndpoint,
                // Every retry would use up the daily quota of the AI service without being counted.
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            };
            _responsesClient = new ResponsesClient(new ApiKeyCredential(ai.ApiKey!), responsesOptions);
        }
    }

    protected abstract Task<string?> ExtractTextAsync(
        byte[] bytes, string fileName, CancellationToken cancellationToken);

    public async Task<DocumentAnalysisResult> AnalyzeAsync(
        int userId,
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        byte[] bytes;
        using (var buffer = new MemoryStream())
        {
            await fileStream.CopyToAsync(buffer, cancellationToken);
            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
        {
            return Empty();
        }

        var text = await ExtractTextAsync(bytes, fileName, cancellationToken);

        if (string.IsNullOrWhiteSpace(text))
        {
            return Empty();
        }

        DocumentAnalysisResult result;

        if (_responsesClient != null)
        {
            try
            {
                await _aiQuota.TakeAsync(userId, cancellationToken);
                var extracted = await TryExtractWithAiAsync(text, cancellationToken);
                result = extracted ?? HeuristicExtraction(text, fileName);
            }
            catch (AiLimitException ex)
            {
                result = HeuristicExtraction(text, fileName) with { Notice = ex.Message };
            }
        }
        else
        {
            result = HeuristicExtraction(text, fileName);
        }

        return result with { ExtractedText = Truncate(text, MaxExtractedTextLength) };
    }

    private static DocumentAnalysisResult Empty() => new(null, null, null, null, null);

    private async Task<DocumentAnalysisResult?> TryExtractWithAiAsync(string text, CancellationToken cancellationToken)
    {
        var input = new List<ResponseItem>
        {
            ResponseItem.CreateUserMessageItem(BuildExtractionPrompt(text)),
        };

        var options = new CreateResponseOptions(_deployment, input)
        {
            Instructions = AnalysisSystemPrompt,
            TextOptions = new ResponseTextOptions
            {
                TextFormat = ResponseTextFormat.CreateJsonSchemaFormat(
                    jsonSchemaFormatName: "document_analysis",
                    jsonSchema: AnalysisSchemaData,
                    jsonSchemaFormatDescription: "Structured document fields extracted from the uploaded file",
                    jsonSchemaIsStrict: true),
            },
        };

        ResponseResult response;
        try
        {
            response = await _responsesClient!.CreateResponseAsync(options, cancellationToken);
        }
        catch (ClientResultException ex) when (ex.Status == StatusCodes.Status429TooManyRequests)
        {
            throw new AiLimitException(AiLimitException.ProviderBusyMessage, ex);
        }
        catch (Exception ex) when (
            ex is ClientResultException or HttpRequestException ||
            (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }

        var json = ExtractJson(response.GetOutputText());
        var dto = JsonSerializer.Deserialize<AnalysisDto>(json, JsonOptions);

        return dto == null ? null : MapDto(dto);
    }

    private static string BuildExtractionPrompt(string text)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Below is the raw text of an uploaded document.");
        builder.AppendLine("Extract the requested fields into the structured format.");
        builder.AppendLine();
        builder.AppendLine("--- DOCUMENT ---");
        builder.AppendLine(Truncate(text, 12_000));
        return builder.ToString();
    }

    private static DocumentAnalysisResult MapDto(AnalysisDto dto) =>
        new(
            NullIfEmpty(dto.Title),
            NullIfEmpty(dto.Category),
            ParseDate(dto.ExpiryDate),
            NullIfEmpty(dto.Description),
            null);

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    private static string ExtractJson(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');

        if (start >= 0 && end > start)
        {
            return text[start..(end + 1)];
        }

        return text.Trim();
    }

    private static string Truncate(string text, int maxLength)
    {
        const string marker = "\n...[truncated]...";

        return text.Length <= maxLength ? text : TextLimit.Cut(text, maxLength - marker.Length) + marker;
    }

    private static DocumentAnalysisResult HeuristicExtraction(string text, string fileName)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var title = lines.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(title))
        {
            title = Path.GetFileNameWithoutExtension(fileName);
        }

        if (title.Length > 200)
        {
            title = TextLimit.Cut(title, 200);
        }

        var description = TextLimit.Cut(text, 1000);

        return new DocumentAnalysisResult(title, null, FindExpiryDate(text), description, null);
    }

    private static DateTime? FindExpiryDate(string text)
    {
        foreach (Match match in Regex.Matches(text, @"(?<!\d)20\d{2}[-/.](1[0-2]|0?[1-9])[-/.](3[01]|[12]\d|0?[1-9])(?!\d)"))
        {
            if (DateTime.TryParse(match.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date;
            }
        }

        return null;
    }

    private sealed class AnalysisDto
    {
        public string? Title { get; set; }
        public string? Category { get; set; }
        public string? ExpiryDate { get; set; }
        public string? Description { get; set; }
    }
}
