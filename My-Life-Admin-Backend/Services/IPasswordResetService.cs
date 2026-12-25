namespace My_Life_Admin.Services;

public interface IPasswordResetService
{
    bool IsAvailable { get; }

    Task RequestAsync(string? email);

    Task<string?> ResetAsync(string? token, string? newPassword);
}
