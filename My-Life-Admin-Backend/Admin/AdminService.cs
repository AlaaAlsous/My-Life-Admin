using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;
using My_Life_Admin.Storage;

namespace My_Life_Admin.Admin;

public sealed class AdminService(
    ApplicationDbContext db,
    IAppSettingsStore settingsStore,
    IInviteRepository invites,
    IOptions<AiOptions> aiOptions,
    TimeProvider timeProvider,
    AccountSessions sessions,
    IFileStorage fileStorage,
    ILogger<AdminService> logger)
{
    public const string UnsupportedError = "unsupported";
    public const string InvalidError = "invalid_request";

    private const int MaxInvites = 100;

    private static readonly TimeSpan InviteLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan NewAccountPeriod = TimeSpan.FromDays(7);

    private bool HasAi => aiOptions.Value.IsConfigured;

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<AdminStatus> GetStatusAsync()
    {
        var newSince = Now - NewAccountPeriod;
        var today = DateOnly.FromDateTime(Now);

        var usage = new AdminUsage(
            Accounts: await db.Users.CountAsync(),
            NewAccounts: await db.Users.CountAsync(u => u.CreatedAt >= newSince),
            StorageBytes: await db.Documents.SumAsync(d => d.FileSize ?? 0),
            LargestUserBytes: await db.Documents
                .GroupBy(d => d.UserId)
                .Select(g => g.Sum(d => d.FileSize ?? 0))
                .OrderByDescending(bytes => bytes)
                .FirstOrDefaultAsync(),
            AiToday: HasAi
                ? await db.AiUsage.Where(u => u.Day == today && u.UserId == AiUsage.WholeApp).SumAsync(u => u.Requests)
                : null);

        return new AdminStatus(ToDto(await settingsStore.GetAsync()), usage);
    }

    public async Task<(AdminSettings? Settings, string? Error)> ChangeSettingsAsync(JsonElement changes)
    {
        if (changes.ValueKind != JsonValueKind.Object)
        {
            return (null, InvalidError);
        }

        string? error = null;
        var saved = await settingsStore.TryChangeAsync(settings =>
        {
            error = Apply(settings, changes);
            return error is null;
        });

        return saved is null ? (null, error) : (ToDto(saved), null);
    }

    public async Task<IEnumerable<AdminInvite>> GetInvitesAsync() =>
        (await invites.GetLatestAsync(MaxInvites))
            .Select(i => new AdminInvite(i.Id, i.Note, i.CreatedAt, i.ExpiresAt, i.UsedAt));

    public async Task<AdminInviteCreated?> CreateInviteAsync(JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var note = string.Empty;
        if (request.TryGetProperty("note", out var value))
        {
            if (value.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            note = value.GetString()!.Trim();
        }

        // PostgreSQL cannot store the null character.
        if (note.Length > Invite.MaxNoteLength || note.Contains('\0'))
        {
            return null;
        }

        var code = InviteCode.New();
        var invite = new Invite
        {
            Id = Guid.CreateVersion7(),
            CodeHash = InviteCode.Hash(code),
            Note = note,
            CreatedAt = Now,
            ExpiresAt = Now + InviteLifetime
        };
        await invites.AddAsync(invite);

        return new AdminInviteCreated(code, invite.ExpiresAt);
    }

    public Task DeleteInviteAsync(Guid id) => invites.DeleteAsync(id);

    public async Task<IEnumerable<AdminAccount>> GetAccountsAsync()
    {
        var accounts = await db.Users
            .OrderByDescending(u => u.CreatedAt)
            .ThenByDescending(u => u.Id)
            .Select(u => new { u.Id, u.Email, u.CreatedAt, StorageBytes = u.Documents.Sum(d => d.FileSize ?? 0) })
            .ToListAsync();

        return accounts.Select(a => new AdminAccount(
            a.Id.ToString(CultureInfo.InvariantCulture), a.Email, a.CreatedAt, a.StorageBytes));
    }

    public Task DeleteAccountAsync(int id) => sessions.RunClosedAsync(id, async () =>
    {
        var files = await db.Documents.Where(d => d.UserId == id).Select(d => d.FilePath).ToListAsync();

        await db.Database.CreateExecutionStrategy().ExecuteAsync(() => DeleteRowsAsync(id));
        await DeleteFilesAsync(files);
    });

    private async Task DeleteRowsAsync(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        await db.Reminders.Where(r => r.UserId == id).ExecuteDeleteAsync();
        await db.Events.Where(e => e.UserId == id).ExecuteDeleteAsync();
        await db.Documents.Where(d => d.UserId == id).ExecuteDeleteAsync();
        await db.ChatMessages.Where(m => m.UserId == id).ExecuteDeleteAsync();
        await db.PriceWatches.Where(w => w.UserId == id).ExecuteDeleteAsync();
        await db.UserSettings.Where(s => s.UserId == id).ExecuteDeleteAsync();
        await db.AiUsage.Where(u => u.UserId == id && u.UserId != AiUsage.WholeApp).ExecuteDeleteAsync();
        await db.Users.Where(u => u.Id == id).ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }

    // One file that cannot be removed must not keep the others. The account is gone, so a new attempt would not find them.
    private async Task DeleteFilesAsync(IEnumerable<string> files)
    {
        var errors = new List<Exception>();

        foreach (var file in files.Where(f => !string.IsNullOrWhiteSpace(f)))
        {
            try
            {
                await fileStorage.DeleteAsync(file);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not remove the file {File} of a removed account.", file);
                errors.Add(ex);
            }
        }

        if (errors.Count > 0)
        {
            throw new AggregateException("The account is removed, but not all of its files.", errors);
        }
    }

    private string? Apply(AppSettings settings, JsonElement changes)
    {
        var changesStorage = false;
        var changesAi = false;

        foreach (var change in changes.EnumerateObject())
        {
            var value = change.Value;
            var isNumber = value.ValueKind == JsonValueKind.Number;

            switch (change.Name)
            {
                case "registration":
                    if (value.ValueKind != JsonValueKind.String || !RegistrationMode.IsValid(value.GetString()))
                    {
                        return InvalidError;
                    }

                    settings.Registration = value.GetString()!;
                    break;

                case "storagePerUserBytes" or "storageTotalBytes":
                    if (!isNumber || !value.TryGetInt64(out var bytes) || bytes <= 0)
                    {
                        return InvalidError;
                    }

                    changesStorage = true;
                    if (change.Name == "storagePerUserBytes")
                    {
                        settings.StoragePerUserBytes = bytes;
                    }
                    else
                    {
                        settings.StorageTotalBytes = bytes;
                    }

                    break;

                case "aiPerUser" or "aiTotal" when HasAi:
                    if (!isNumber || !value.TryGetInt32(out var requests) || requests <= 0)
                    {
                        return InvalidError;
                    }

                    changesAi = true;
                    if (change.Name == "aiPerUser")
                    {
                        settings.AiPerUser = requests;
                    }
                    else
                    {
                        settings.AiTotal = requests;
                    }

                    break;

                case "aiPaused" when HasAi:
                    if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    {
                        return InvalidError;
                    }

                    settings.AiPaused = value.GetBoolean();
                    break;

                default:
                    return UnsupportedError;
            }
        }

        return (changesStorage && settings.StoragePerUserBytes > settings.StorageTotalBytes) ||
            (changesAi && settings.AiPerUser > settings.AiTotal)
                ? InvalidError
                : null;
    }

    private AdminSettings ToDto(AppSettings settings) => new(
        settings.Registration,
        settings.StoragePerUserBytes,
        settings.StorageTotalBytes,
        HasAi ? settings.AiPerUser : null,
        HasAi ? settings.AiTotal : null,
        HasAi ? settings.AiPaused : null);
}
