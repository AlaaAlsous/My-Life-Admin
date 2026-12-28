using Microsoft.EntityFrameworkCore;
using My_Life_Admin.Data;
using My_Life_Admin.Storage;

namespace My_Life_Admin.Services;

public class DocumentSizeBackfill(
    ApplicationDbContext db, IFileStorage fileStorage, ILogger<DocumentSizeBackfill> logger)
{
    // Fills in the file size of documents uploaded before sizes were saved. Safe to run repeatedly.
    public async Task<int> RunAsync()
    {
        var documents = await db.Documents
            .Where(d => d.FileSize == null)
            .Select(d => new { d.Id, d.FilePath })
            .ToListAsync();

        foreach (var document in documents)
        {
            var size = await GetSizeAsync(document.FilePath);
            await db.Documents
                .Where(d => d.Id == document.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.FileSize, size));
        }

        if (documents.Count > 0)
        {
            logger.LogInformation("Saved the file size of {Count} existing documents.", documents.Count);
        }

        return documents.Count;
    }

    private async Task<long> GetSizeAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return 0;
        }

        await using var content = await fileStorage.OpenReadAsync(key);
        return content?.Length ?? 0;
    }
}
