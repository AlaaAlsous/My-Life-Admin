using My_Life_Admin.Models;

namespace My_Life_Admin.Services;

public interface IPriceWatchService
{
    Task<List<PriceWatch>> GetByUserIdAsync(int userId);
    Task<PriceWatch> AddAsync(int userId, string? link, CancellationToken cancellationToken);
    Task<PriceWatch?> CheckAsync(int id, int userId, CancellationToken cancellationToken);
    Task DeleteAsync(int id, int userId);
    Task CheckDueAsync(CancellationToken cancellationToken);
    Task SendChangesAsync(CancellationToken cancellationToken);
}
