using Microsoft.EntityFrameworkCore;
using My_Life_Admin.Data;
using My_Life_Admin.Models;

namespace My_Life_Admin.Repositories;

public class DocumentRepository : IDocumentRepository
{
    private readonly ApplicationDbContext _context;

    public DocumentRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Document?> GetByIdAsync(int id)
    {
        return await _context.Documents.FindAsync(id);
    }

    public async Task<IEnumerable<Document>> GetAllAsync()
    {
        return await _context.Documents.ToListAsync();
    }

    public async Task AddAsync(Document document)
    {
        await _context.Documents.AddAsync(document);
    }

    public void Update(Document document)
    {
        _context.Documents.Update(document);
    }

    public void Delete(Document document)
    {
        _context.Documents.Remove(document);
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }

    public async Task<Document?> GetByIdForUserAsync(int id, int userId)
    {
        return await _context.Documents
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
    }

    public async Task<IEnumerable<Document>> GetAllForUserAsync(int userId)
    {
        return await _context.Documents
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.UploadedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<Document>> SearchAsync(int userId, string query)
    {
        if (_context.Database.IsNpgsql())
        {
            return await SearchIgnoringCaseAsync(userId, query);
        }

        return await _context.Documents
            .Where(d => d.UserId == userId)
            .Where(d =>
                d.Title.Contains(query) ||
                (d.Description != null && d.Description.Contains(query)) ||
                (d.Category != null && d.Category.Contains(query)))
            .ToListAsync();
    }

    // SQL Server ignores case by itself; PostgreSQL only does it with ILIKE.
    private async Task<IEnumerable<Document>> SearchIgnoringCaseAsync(int userId, string query)
    {
        const string escape = "\\";
        var escaped = query.Replace(escape, escape + escape).Replace("%", escape + "%").Replace("_", escape + "_");
        var pattern = $"%{escaped}%";

        return await _context.Documents
            .Where(d => d.UserId == userId)
            .Where(d =>
                EF.Functions.ILike(d.Title, pattern, escape) ||
                (d.Description != null && EF.Functions.ILike(d.Description, pattern, escape)) ||
                (d.Category != null && EF.Functions.ILike(d.Category, pattern, escape)))
            .ToListAsync();
    }

    public async Task<long> GetStoredBytesAsync(int userId)
    {
        return await _context.Documents
            .Where(d => d.UserId == userId)
            .SumAsync(d => d.FileSize ?? 0);
    }

    public async Task<long> GetTotalStoredBytesAsync()
    {
        return await _context.Documents.SumAsync(d => d.FileSize ?? 0);
    }

    public async Task<IEnumerable<Document>> GetExpiringWithinAsync(int userId, int days)
    {
        var today = DateTime.UtcNow;
        var expiryLimit = today.AddDays(days);

        return await _context.Documents
            .Where(d => d.UserId == userId)
            .Where(d =>
                d.ExpiryDate.HasValue &&
                d.ExpiryDate.Value >= today &&
                d.ExpiryDate.Value <= expiryLimit)
            .OrderBy(d => d.ExpiryDate)
            .ToListAsync();
    }
}