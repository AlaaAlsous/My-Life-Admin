using My_Life_Admin.Models;

namespace My_Life_Admin.Repositories;

public interface IInviteRepository
{
    Task<IReadOnlyList<Invite>> GetLatestAsync(int count);
    Task<bool> IsUsableAsync(byte[] codeHash);
    Task AddAsync(Invite invite);
    Task DeleteAsync(Guid id);

    // Uses the invite and creates the account together. False when the invite is no longer usable.
    Task<bool> TryAddUserAsync(User user, byte[] codeHash);
}
