using Microsoft.Extensions.Options;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;
using My_Life_Admin.Storage;

namespace My_Life_Admin.Services;

public class DocumentService : IDocumentService
{
    private readonly IDocumentRepository _documentRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IDocumentEventSynchronizer _eventSynchronizer;
    private readonly IReminderRepository _reminderRepository;
    private readonly UploadLock _uploadLock;
    private readonly int _maxMegabytesPerUser;

    public DocumentService(
        IDocumentRepository documentRepository,
        IFileStorage fileStorage,
        IDocumentEventSynchronizer eventSynchronizer,
        IReminderRepository reminderRepository,
        UploadLock uploadLock,
        IOptions<FileStorageOptions> storageOptions)
    {
        _documentRepository = documentRepository;
        _fileStorage = fileStorage;
        _eventSynchronizer = eventSynchronizer;
        _reminderRepository = reminderRepository;
        _uploadLock = uploadLock;
        _maxMegabytesPerUser = storageOptions.Value.MaxMegabytesPerUser;
    }

    public async Task<Document?> GetByIdAsync(int id, int userId)
    {
        return await _documentRepository.GetByIdForUserAsync(id, userId);
    }

    public async Task<IEnumerable<Document>> GetAllAsync(int userId)
    {
        return await _documentRepository.GetAllForUserAsync(userId);
    }

    public async Task<IEnumerable<Document>> SearchAsync(int userId, string query)
    {
        return await _documentRepository.SearchAsync(userId, query);
    }

    public async Task<IEnumerable<Document>> GetExpiringWithinAsync(int userId, int days)
    {
        return await _documentRepository.GetExpiringWithinAsync(userId, days);
    }

    public async Task<Document> CreateAsync(Document document, Stream content)
    {
        using var _ = await _uploadLock.AcquireAsync(document.UserId);

        var size = content.Length;
        var storedBytes = await _documentRepository.GetStoredBytesAsync(document.UserId);

        if (storedBytes + size > _maxMegabytesPerUser * 1024L * 1024L)
        {
            throw new StorageLimitException(_maxMegabytesPerUser);
        }

        document.FileSize = size;
        var extension = Path.GetExtension(document.FileName);
        document.FilePath = await _fileStorage.SaveAsync(content, extension);

        try
        {
            await _documentRepository.AddAsync(document);
            await _eventSynchronizer.SyncAsync(document);
            await _documentRepository.SaveChangesAsync();
        }
        catch
        {
            await _fileStorage.DeleteAsync(document.FilePath);
            throw;
        }

        return document;
    }

    public async Task<Document?> UpdateAsync(int id, int userId, Document changes)
    {
        var document = await _documentRepository.GetByIdForUserAsync(id, userId);

        if (document == null)
        {
            return null;
        }

        document.Title = changes.Title;
        document.Description = changes.Description;
        document.Category = changes.Category;
        document.ExpiryDate = changes.ExpiryDate;

        _documentRepository.Update(document);
        await _eventSynchronizer.SyncAsync(document);
        await _documentRepository.SaveChangesAsync();

        return document;
    }

    public async Task<Document?> SaveExtractedTextAsync(int id, int userId, string text)
    {
        var document = await _documentRepository.GetByIdForUserAsync(id, userId);

        if (document == null)
        {
            return null;
        }

        document.ExtractedText = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        _documentRepository.Update(document);
        await _documentRepository.SaveChangesAsync();

        return document;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        var document = await _documentRepository.GetByIdForUserAsync(id, userId);

        if (document == null)
        {
            return false;
        }

        // Cascade: delete reminders linked directly to the document.
        var reminders = await _reminderRepository.GetByDocumentIdAsync(document.Id);

        foreach (var reminder in reminders)
        {
            _reminderRepository.Delete(reminder);
        }

        await _eventSynchronizer.RemoveAsync(document);
        _documentRepository.Delete(document);
        await _documentRepository.SaveChangesAsync();
        await _fileStorage.DeleteAsync(document.FilePath);

        return true;
    }

    public async Task<DocumentFile?> OpenFileAsync(int id, int userId)
    {
        var document = await _documentRepository.GetByIdForUserAsync(id, userId);

        if (document == null)
        {
            return null;
        }

        var content = await _fileStorage.OpenReadAsync(document.FilePath);

        return content == null ? null : new DocumentFile(document, content);
    }
}
