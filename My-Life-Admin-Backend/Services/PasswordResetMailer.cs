using System.Collections.Concurrent;

namespace My_Life_Admin.Services;

public class PasswordResetMailer(
    IConfiguration configuration,
    IHostEnvironment environment,
    IServiceScopeFactory scopeFactory,
    ILogger<PasswordResetMailer> logger) : IPasswordResetMailer
{
    public static readonly TimeSpan MailInterval = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<int, DateTime> _lastSent = new();
    private readonly string? _publicUrl = configuration["PublicUrl"]?.Trim().TrimEnd('/');

    private readonly bool _hasSmtp =
        !string.IsNullOrWhiteSpace(configuration["Email:SmtpHost"]) &&
        !string.IsNullOrWhiteSpace(configuration["Email:SmtpPort"]) &&
        !string.IsNullOrWhiteSpace(configuration["Email:Password"]) &&
        !string.IsNullOrWhiteSpace(configuration["Email:FromEmail"]);

    public bool IsAvailable =>
        Uri.TryCreate(_publicUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        (_hasSmtp || environment.IsDevelopment());

    // Sends in the background, so the response time does not reveal whether the account exists.
    public void Send(int userId, string email, string token)
    {
        var now = DateTime.UtcNow;
        var sentAt = _lastSent.AddOrUpdate(
            userId, now, (_, previous) => now - previous < MailInterval ? previous : now);

        if (sentAt == now)
        {
            _ = Task.Run(() => SendAsync(userId, email, token));
        }
    }

    private async Task SendAsync(int userId, string email, string token)
    {
        // Browsers never send the part after # to a server, so the token does not end up in any log.
        var link = $"{_publicUrl}/#reset={token}";

        if (!_hasSmtp)
        {
            logger.LogInformation("Email is not set up. Password reset link: {Link}", link);
            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IEmailService>().SendPasswordResetAsync(email, link);
        }
        catch (Exception ex)
        {
            _lastSent.TryRemove(userId, out _);
            logger.LogError(ex, "Failed to send password reset email to user {UserId}", userId);
        }
    }
}
