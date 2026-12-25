using System.Net;
using System.Net.Mail;

namespace My_Life_Admin.Services;

public class SmtpEmailSender(IConfiguration configuration) : IEmailSender
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    public async Task SendAsync(MailMessage message)
    {
        var host = configuration["Email:SmtpHost"];
        var port = int.Parse(configuration["Email:SmtpPort"]!);
        var username = configuration["Email:Username"];
        var password = configuration["Email:Password"];

        using var smtpClient = new SmtpClient(host, port)
        {
            Credentials = new NetworkCredential(username, password),
            EnableSsl = true
        };

        // SmtpClient.Timeout does not apply to async calls.
        using var timeout = new CancellationTokenSource(Timeout);
        await smtpClient.SendMailAsync(message, timeout.Token);
    }
}