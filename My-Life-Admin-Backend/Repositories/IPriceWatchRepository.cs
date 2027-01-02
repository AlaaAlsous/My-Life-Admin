using My_Life_Admin.Models;
using My_Life_Admin.Prices;

namespace My_Life_Admin.Repositories;

public interface IPriceWatchRepository
{
    Task<List<PriceWatch>> GetByUserIdAsync(int userId);
    Task<PriceWatch?> GetByIdAndUserIdAsync(int id, int userId);
    Task<List<PriceWatch>> GetToCheckAsync(DateTime now);
    Task<List<PriceWatch>> GetToNotifyAsync(DateTime now);
    Task AddAsync(PriceWatch watch);
    Task SaveReadingAsync(int id, PriceReading reading, DateTime now, DateTime nextCheckAt);
    Task SaveErrorAsync(int id, string error, DateTime nextCheckAt);
    Task<bool> TryStartNotifyingAsync(int id, DateTime now, DateTime retryAt);
    Task MarkAsNotifiedAsync(int id, decimal price, DateTime now);
    Task DeleteAsync(int id, int userId);
}
