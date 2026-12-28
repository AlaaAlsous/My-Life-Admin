using My_Life_Admin.Models;

namespace My_Life_Admin.Services;

public interface IAppSettingsStore
{
    Task<AppSettings> GetAsync(CancellationToken cancellationToken = default);

    // Saves nothing when the change returns false.
    Task<AppSettings?> TryChangeAsync(Func<AppSettings, bool> change, CancellationToken cancellationToken = default);
}
