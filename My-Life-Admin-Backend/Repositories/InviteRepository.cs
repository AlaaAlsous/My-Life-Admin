using Microsoft.EntityFrameworkCore;
using My_Life_Admin.Data;
using My_Life_Admin.Models;

namespace My_Life_Admin.Repositories;

public sealed class InviteRepository(ApplicationDbContext db, TimeProvider timeProvider) : IInviteRepository
{
    public async Task<IReadOnlyList<Invite>> GetLatestAsync(int count) =>
        await db.Invites.AsNoTracking().OrderByDescending(i => i.CreatedAt).Take(count).ToListAsync();

    public Task<bool> IsUsableAsync(byte[] codeHash) => Usable(codeHash, Now).AnyAsync();

    public async Task AddAsync(Invite invite)
    {
        db.Invites.Add(invite);
        await db.SaveChangesAsync();
    }

    public Task DeleteAsync(Guid id) => db.Invites.Where(i => i.Id == id).ExecuteDeleteAsync();

    public Task<bool> TryAddUserAsync(User user, byte[] codeHash) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // The strategy may run this again after a lost connection.
            db.ChangeTracker.Clear();
            user.Id = 0;

            await using var transaction = await db.Database.BeginTransactionAsync();
            var now = Now;

            // The check and the use are one statement, so two people cannot use the same code.
            if (await Usable(codeHash, now).ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedAt, now)) != 1)
            {
                return false;
            }

            db.Users.Add(user);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        });

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private IQueryable<Invite> Usable(byte[] codeHash, DateTime now) =>
        db.Invites.Where(i => i.CodeHash == codeHash && i.UsedAt == null && i.ExpiresAt > now);
}
