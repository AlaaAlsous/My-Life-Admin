using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using My_Life_Admin.Options;

namespace My_Life_Admin.Ai;

// Reads documents on the server itself, with Poppler, Tesseract and libheif.
public sealed class LocalDocumentAnalyzer(
    IOptions<LocalOcrOptions> ocrOptions,
    IOptions<AiOptions> aiOptions,
    IAiQuota aiQuota,
    ILogger<LocalDocumentAnalyzer> logger) : DocumentAnalyzer(aiOptions, aiQuota)
{
    private const int MinTextCharactersPerPage = 20;
    private const int EnoughCharacters = 12_000;

    // The proxy drops requests that take longer than 100 seconds, and the AI needs some of them.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(70);

    private readonly SemaphoreSlim _lock = new(1, 1);

    protected override async Task<string?> ExtractTextAsync(
        byte[] bytes, string fileName, CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cancellation.CancelAfter(Timeout);
        var token = cancellation.Token;

        var directory = Directory.CreateTempSubdirectory("mylife-");

        try
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var filePath = Path.Combine(directory.FullName, "document" + extension);
            await File.WriteAllBytesAsync(filePath, bytes, token);

            await _lock.WaitAsync(token);
            try
            {
                var text = extension switch
                {
                    ".pdf" => await ReadPdfAsync(filePath, directory.FullName, token),
                    ".heic" => await ReadHeicAsync(filePath, directory.FullName, token),
                    _ => await RunOcrAsync(filePath, token)
                };

                return Clean(text);
            }
            finally
            {
                _lock.Release();
            }
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiServiceException("Reading the document took too long.", ex);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogError(ex, "Could not read the document.");
            throw new AiServiceException("The document could not be read.", ex);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private async Task<string> ReadPdfAsync(string filePath, string directory, CancellationToken token)
    {
        var output = await RunAsync("pdftotext", token, "-layout", "-enc", "UTF-8", filePath, "-");
        var text = new StringBuilder();
        var pages = output.TrimEnd('\n').Split('\f');
        var pageCount = pages.Length > 1 ? pages.Length - 1 : pages.Length;

        for (var i = 0; i < pageCount && text.Length < EnoughCharacters; i++)
        {
            var page = pages[i];

            if (page.Count(char.IsLetterOrDigit) < MinTextCharactersPerPage)
            {
                var number = (i + 1).ToString();
                var imagePath = Path.Combine(directory, "page");
                await RunAsync(
                    "pdftoppm", token,
                    "-f", number, "-l", number, "-scale-to", "2600", "-gray", "-png", "-singlefile",
                    filePath, imagePath);
                page = await RunOcrAsync(imagePath + ".png", token);
            }

            text.Append(page).Append("\n\n");
        }

        return text.ToString();
    }

    private async Task<string> ReadHeicAsync(string filePath, string directory, CancellationToken token)
    {
        var imagePath = Path.Combine(directory, "converted.png");
        await RunAsync("heif-convert", token, filePath, imagePath);

        return await RunOcrAsync(imagePath, token);
    }

    private Task<string> RunOcrAsync(string imagePath, CancellationToken token) =>
        RunAsync("tesseract", token, imagePath, "stdout", "-l", ocrOptions.Value.Languages, "--psm", "1");

    private static string Clean(string text)
    {
        text = text.Replace("\0", "").Replace("\f", "\n");
        text = Regex.Replace(text, @"[ \t]{3,}", "  ");
        return Regex.Replace(text, @"(\r?\n\s*){3,}", "\n\n").Trim();
    }

    private static async Task<string> RunAsync(string program, CancellationToken token, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(program, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };

        using var process = Start(startInfo);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(token);
            var error = process.StandardError.ReadToEndAsync(token);
            await process.WaitForExitAsync(token);

            return process.ExitCode == 0
                ? await output
                : throw new InvalidOperationException($"{program} failed: {await error}");
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }

    private static Process Start(ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo)
                ?? throw new InvalidOperationException($"{startInfo.FileName} could not be started.");
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException(
                $"{startInfo.FileName} is not installed. Run the app with Docker, or set LocalOcr:Enabled to false.", ex);
        }
    }
}
