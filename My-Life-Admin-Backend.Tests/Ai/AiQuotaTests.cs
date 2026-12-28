using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using My_Life_Admin.Ai;
using My_Life_Admin.Data;
using My_Life_Admin.Options;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Ai;

public sealed class AiQuotaTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"mylife-quota-{Guid.NewGuid():N}.db");
    private readonly ServiceProvider _services;
    private readonly FakeTime _time = new() { Now = new DateTimeOffset(2026, 12, 28, 23, 59, 0, TimeSpan.Zero) };
    private readonly AiOptions _options = new()
    {
        Endpoint = "https://ai.example.com",
        ApiKey = "test-key",
        Deployment = "test",
        DailyRequestsPerUser = 3,
        DailyRequestsTotal = 5
    };

    public AiQuotaTests()
    {
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(o => o.UseSqlite($"Data Source={_databasePath};Pooling=False"))
            .AddOptions()
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(_options))
            .AddScoped<IAppSettingsStore, AppSettingsStore>()
            .BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _services.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    [Fact]
    public async Task TakeAsync_UserLimitReached_ThrowsOnlyForThatUser()
    {
        var quota = CreateQuota();
        await TakeAsync(quota, userId: 1, times: 3);

        var error = await Assert.ThrowsAsync<AiLimitException>(() => quota.TakeAsync(1));

        Assert.Equal(AiLimitException.UserLimitMessage(3), error.Message);
        await quota.TakeAsync(2);
    }

    [Fact]
    public async Task TakeAsync_AppLimitReached_ThrowsWithoutCountingForUser()
    {
        var quota = CreateQuota();
        await TakeAsync(quota, userId: 1, times: 3);
        await TakeAsync(quota, userId: 2, times: 2);

        var error = await Assert.ThrowsAsync<AiLimitException>(() => quota.TakeAsync(3));

        Assert.Equal(AiLimitException.AppLimitMessage, error.Message);
        Assert.Equal(0, await CountAsync(3));
    }

    [Fact]
    public async Task TakeAsync_RefusedRequests_DoNotUseTheAppLimit()
    {
        var quota = CreateQuota();
        await TakeAsync(quota, userId: 1, times: 3);

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<AiLimitException>(() => quota.TakeAsync(1));
        }

        await TakeAsync(quota, userId: 2, times: 2);
    }

    [Fact]
    public async Task TakeAsync_NewDay_StartsOver()
    {
        var quota = CreateQuota();
        await TakeAsync(quota, userId: 1, times: 3);
        await Assert.ThrowsAsync<AiLimitException>(() => quota.TakeAsync(1));

        _time.Now = _time.Now.AddMinutes(1);

        await quota.TakeAsync(1);
    }

    [Fact]
    public async Task TakeAsync_AfterRestart_KeepsCounting()
    {
        await TakeAsync(CreateQuota(), userId: 1, times: 3);

        await Assert.ThrowsAsync<AiLimitException>(() => CreateQuota().TakeAsync(1));
    }

    [Fact]
    public async Task TakeAsync_SimultaneousRequests_NeverPassTheLimits()
    {
        var quota = CreateQuota();

        var results = await Task.WhenAll(Enumerable.Range(0, 24).Select(i => Task.Run(async () =>
        {
            try
            {
                await quota.TakeAsync(1 + (i % 4));
                return true;
            }
            catch (AiLimitException)
            {
                return false;
            }
        })));

        Assert.Equal(5, results.Count(taken => taken));
        Assert.Equal(5, await CountAsync(0));
    }

    [Fact]
    public async Task TakeAsync_Paused_StopsAndCountsNothing()
    {
        await ChangeAsync(s => s.AiPaused = true);

        var error = await Assert.ThrowsAsync<AiLimitException>(() => CreateQuota().TakeAsync(1));

        Assert.Equal(AiLimitException.PausedMessage, error.Message);
        Assert.Equal(0, await CountAsync(1));
    }

    [Fact]
    public async Task TakeAsync_LimitChanged_AppliesAtOnce()
    {
        var quota = CreateQuota();
        await TakeAsync(quota, userId: 1, times: 3);

        await ChangeAsync(s => s.AiPerUser = 4);

        await quota.TakeAsync(1);
        var error = await Assert.ThrowsAsync<AiLimitException>(() => quota.TakeAsync(1));
        Assert.Equal(AiLimitException.UserLimitMessage(4), error.Message);
    }

    [Fact]
    public async Task TakeAsync_AiNotConfigured_CountsNothing()
    {
        _options.ApiKey = null;
        _options.DailyRequestsPerUser = 0;

        await CreateQuota().TakeAsync(1);

        Assert.Equal(0, await CountAsync(1));
    }

    private async Task ChangeAsync(Action<My_Life_Admin.Models.AppSettings> change)
    {
        using var scope = _services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAppSettingsStore>().TryChangeAsync(s =>
        {
            change(s);
            return true;
        });
    }

    private AiQuota CreateQuota() => new(
        _services.GetRequiredService<IServiceScopeFactory>(),
        Microsoft.Extensions.Options.Options.Create(_options),
        _time);

    private static async Task TakeAsync(AiQuota quota, int userId, int times)
    {
        for (var i = 0; i < times; i++)
        {
            await quota.TakeAsync(userId);
        }
    }

    private async Task<int> CountAsync(int userId)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.AiUsage.Where(u => u.UserId == userId).SumAsync(u => u.Requests);
    }

    private sealed class FakeTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
