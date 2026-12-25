using My_Life_Admin.Models;

namespace My_Life_Admin.Repositories;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email);
    Task<bool> ExistsByEmailAsync(string email);

    Task<string?> GetPasswordHashAsync(int id);

    Task AddUserAsync(User user);
    Task<bool> TryReplacePasswordHashAsync(int id, string currentHash, string newHash);
}
