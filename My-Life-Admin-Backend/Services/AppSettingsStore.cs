using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;

namespace My_Life_Admin.Services;

// The configuration decides until the settings are changed for the first time. After that, the database does.
public sealed class AppSettingsStore(
    ApplicationDbContext db,
    IOptions<RegistrationOptions> registrationOptions,
    IOptions<FileStorageOptions> storageOptions,
    IOptions<AiOptions> aiOptions) : IAppSettingsStore
{
    private const long BytesPerMegabyte = 1024 * 1024;

    private static readonly SemaphoreSlim ChangeLock = new(1, 1);

    public async Task<AppSettings> GetAsync(CancellationToken cancellationToken = default) =>
        await db.AppSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? FromConfiguration();

    public async Task<AppSettings?> TryChangeAsync(
        Func<AppSettings, bool> change, CancellationToken cancellationToken = default)
    {
        await ChangeLock.WaitAsync(cancellationToken);
        try
        {
            var settings = await db.AppSettings.SingleOrDefaultAsync(cancellationToken);
            var isNew = settings is null;
            settings ??= FromConfiguration();

            if (!change(settings))
            {
                db.ChangeTracker.Clear();
                return null;
            }

            if (isNew)
            {
                db.AppSettings.Add(settings);
            }

            await db.SaveChangesAsync(cancellationToken);
            return settings;
        }
        finally
        {
            ChangeLock.Release();
        }
    }

    private AppSettings FromConfiguration() => new()
    {
        Registration = registrationOptions.Value.CodeRequired ? RegistrationMode.Code : RegistrationMode.Open,
        StoragePerUserBytes = storageOptions.Value.MaxMegabytesPerUser * BytesPerMegabyte,
        StorageTotalBytes = storageOptions.Value.MaxMegabytesTotal * BytesPerMegabyte,
        AiPerUser = aiOptions.Value.DailyRequestsPerUser,
        AiTotal = aiOptions.Value.DailyRequestsTotal
    };
}
