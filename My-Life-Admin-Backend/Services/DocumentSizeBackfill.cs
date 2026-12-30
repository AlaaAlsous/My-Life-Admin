using Microsoft.EntityFrameworkCore;
using My_Life_Admin.Data;
using My_Life_Admin.Storage;

namespace My_Life_Admin.Services;

public class DocumentSizeBackfill(
    ApplicationDbContext db, IFileStorage fileStorage, ILogger<DocumentSizeBackfill> logger)
{
    public TimeSpan FileTimeout { get; init; } = TimeSpan.FromSeconds(10);

    // Fills in the file size of documents uploaded before sizes were saved. Safe to run repeatedly.
    // A file that is missing or cannot be read is tried again on the next run.
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        // An empty file cannot be uploaded, so 0 bytes was saved while the file was missing.
        var documents = await db.Documents
            .Where(d => d.FileSize == null || (d.FileSize == 0 && d.FilePath != ""))
            .Select(d => new { d.Id, d.FilePath })
            .ToListAsync(cancellationToken);
        var saved = 0;

        foreach (var document in documents)
        {
            if (await GetSizeAsync(document.Id, document.FilePath, cancellationToken) is not { } size)
            {
                continue;
            }

            await db.Documents
                .Where(d => d.Id == document.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.FileSize, size), cancellationToken);
            saved++;
        }

        if (saved > 0)
        {
            logger.LogInformation("Saved the file size of {Count} existing documents.", saved);
        }

        return saved;
    }

    private async Task<long?> GetSizeAsync(int documentId, string key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return 0;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(FileTimeout);

        try
        {
            await using var content = await fileStorage.OpenReadAsync(key, timeout.Token);

            if (content == null)
            {
                logger.LogWarning("The file of document {DocumentId} is missing.", documentId);
            }

            return content?.Length;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not read the file of document {DocumentId}.", documentId);
            return null;
        }
    }
}
