using My_Life_Admin.Data;
using My_Life_Admin.Options;
using My_Life_Admin.Services;
using static Microsoft.Extensions.Options.Options;

namespace MyLife_Admin.Tests;

public static class TestSettings
{
    public static IAppSettingsStore Store(ApplicationDbContext db, FileStorageOptions? storage = null) =>
        new AppSettingsStore(
            db, Create(new RegistrationOptions()), Create(storage ?? new FileStorageOptions()), Create(new AiOptions()));
}
