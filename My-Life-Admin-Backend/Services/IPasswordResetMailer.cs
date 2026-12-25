namespace My_Life_Admin.Services;

public interface IPasswordResetMailer
{
    bool IsAvailable { get; }

    void Send(int userId, string email, string token);
}
