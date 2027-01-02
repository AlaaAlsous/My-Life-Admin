using My_Life_Admin.Models;

namespace My_Life_Admin.Services;

public interface IEmailService
{
    Task SendReminderAsync(
        string email,
        string subject,
        string message);

    Task SendPasswordResetAsync(string email, string link);

    Task SendPriceChangeAsync(string email, PriceWatch watch);
}