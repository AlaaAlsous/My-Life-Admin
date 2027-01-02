using Microsoft.EntityFrameworkCore;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Prices;

namespace My_Life_Admin.Repositories;

// Changes are made in the database itself, because the user and the background job can change a row at the same time.
public class PriceWatchRepository(ApplicationDbContext db) : IPriceWatchRepository
{
    public Task<List<PriceWatch>> GetByUserIdAsync(int userId) =>
        db.PriceWatches
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .ToListAsync();

    public Task<PriceWatch?> GetByIdAndUserIdAsync(int id, int userId) =>
        db.PriceWatches.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId);

    public Task<List<PriceWatch>> GetToCheckAsync(DateTime now) =>
        db.PriceWatches
            .AsNoTracking()
            .Where(w => w.NextCheckAt <= now)
            .OrderBy(w => w.NextCheckAt)
            .ToListAsync();

    public Task<List<PriceWatch>> GetToNotifyAsync(DateTime now) =>
        db.PriceWatches
            .AsNoTracking()
            .Include(w => w.User)
                .ThenInclude(u => u.Settings)
            .Where(w => w.NotifyAt <= now)
            .OrderBy(w => w.NotifyAt)
            .ToListAsync();

    public async Task AddAsync(PriceWatch watch)
    {
        db.PriceWatches.Add(watch);
        await db.SaveChangesAsync();
    }

    public Task SaveReadingAsync(int id, PriceReading reading, DateTime now, DateTime nextCheckAt)
    {
        var price = reading.Price;

        return db.PriceWatches
            .Where(w => w.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.PreviousPrice, w => w.Price == price ? w.PreviousPrice : w.Price)
                .SetProperty(w => w.PriceChangedAt, w => w.Price == price ? w.PriceChangedAt : now)
                .SetProperty(w => w.NotifyAt, w => w.NotifiedPrice == price ? null : w.NotifyAt ?? now)
                .SetProperty(w => w.Price, price)
                .SetProperty(w => w.Currency, w => reading.Currency ?? w.Currency)
                .SetProperty(w => w.CheckedAt, now)
                .SetProperty(w => w.NextCheckAt, nextCheckAt)
                .SetProperty(w => w.LastError, (string?)null));
    }

    public Task SaveErrorAsync(int id, string error, DateTime nextCheckAt) =>
        db.PriceWatches
            .Where(w => w.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.LastError, error)
                .SetProperty(w => w.NextCheckAt, nextCheckAt));

    public async Task<bool> TryStartNotifyingAsync(int id, DateTime now, DateTime retryAt) =>
        await db.PriceWatches
            .Where(w => w.Id == id && w.NotifyAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.NotifyAt, retryAt)) == 1;

    // The price can have changed again while the email was sent.
    public Task MarkAsNotifiedAsync(int id, decimal price, DateTime now) =>
        db.PriceWatches
            .Where(w => w.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.NotifiedPrice, price)
                .SetProperty(w => w.NotifyAt, w => w.Price == price ? null : now));

    public Task DeleteAsync(int id, int userId) =>
        db.PriceWatches.Where(w => w.Id == id && w.UserId == userId).ExecuteDeleteAsync();
}
