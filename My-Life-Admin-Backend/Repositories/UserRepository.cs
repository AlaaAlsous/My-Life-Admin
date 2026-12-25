using Microsoft.EntityFrameworkCore;
using My_Life_Admin.Data;
using My_Life_Admin.Models;

namespace My_Life_Admin.Repositories;

public class UserRepository(ApplicationDbContext db) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == email);

    public Task<bool> ExistsByEmailAsync(string email) =>
        db.Users.AnyAsync(u => u.Email == email);

    public Task<string?> GetPasswordHashAsync(int id) =>
        db.Users.Where(u => u.Id == id).Select(u => u.PasswordHash).FirstOrDefaultAsync();

    // Comparing in the update itself lets a reset link work only once, also when it is used twice at the same time.
    public async Task<bool> TryReplacePasswordHashAsync(int id, string currentHash, string newHash) =>
        await db.Users
            .Where(u => u.Id == id && u.PasswordHash == currentHash)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, newHash)) == 1;

    public async Task AddUserAsync(User user)
    {
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();
    }
}
