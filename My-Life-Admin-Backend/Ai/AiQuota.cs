using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Services;

namespace My_Life_Admin.Ai;

// Counts in the database, so the limits hold after a restart. Days are in UTC.
public sealed class AiQuota(
    IServiceScopeFactory scopeFactory,
    IOptions<AiOptions> aiOptions,
    TimeProvider timeProvider) : IAiQuota
{
    private readonly SemaphoreSlim _createLock = new(1, 1);

    public async Task TakeAsync(int userId, CancellationToken cancellationToken = default)
    {
        if (!aiOptions.Value.IsConfigured)
        {
            return;
        }

        var day = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var limits = await scope.ServiceProvider.GetRequiredService<IAppSettingsStore>().GetAsync(cancellationToken);

        if (limits.AiPaused)
        {
            throw new AiLimitException(AiLimitException.PausedMessage);
        }

        await _createLock.WaitAsync(cancellationToken);
        try
        {
            await EnsureCounterAsync(db, day, userId, cancellationToken);
            await EnsureCounterAsync(db, day, AiUsage.WholeApp, cancellationToken);
        }
        finally
        {
            _createLock.Release();
        }

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            if (!await TryCountAsync(db, day, userId, limits.AiPerUser, cancellationToken))
            {
                throw new AiLimitException(AiLimitException.UserLimitMessage(limits.AiPerUser));
            }

            if (!await TryCountAsync(db, day, AiUsage.WholeApp, limits.AiTotal, cancellationToken))
            {
                throw new AiLimitException(AiLimitException.AppLimitMessage);
            }

            await transaction.CommitAsync(cancellationToken);
        });
    }

    // The check and the increase are one statement, so simultaneous requests cannot pass the limit.
    private static async Task<bool> TryCountAsync(
        ApplicationDbContext db, DateOnly day, int userId, int limit, CancellationToken cancellationToken) =>
        await db.AiUsage
            .Where(u => u.Day == day && u.UserId == userId && u.Requests < limit)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Requests, u => u.Requests + 1), cancellationToken) == 1;

    private static async Task EnsureCounterAsync(
        ApplicationDbContext db, DateOnly day, int userId, CancellationToken cancellationToken)
    {
        if (await ExistsAsync(db, day, userId, cancellationToken))
        {
            return;
        }

        db.AiUsage.Add(new AiUsage { Day = day, UserId = userId });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();

            // Another instance of the app may have created it first.
            if (!await ExistsAsync(db, day, userId, cancellationToken))
            {
                throw;
            }
        }
    }

    private static Task<bool> ExistsAsync(
        ApplicationDbContext db, DateOnly day, int userId, CancellationToken cancellationToken) =>
        db.AiUsage.AnyAsync(u => u.Day == day && u.UserId == userId, cancellationToken);
}
