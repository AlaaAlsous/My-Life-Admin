using System.Net.Mail;
using My_Life_Admin.Models;
using My_Life_Admin.Prices;

namespace My_Life_Admin.Services;

public class EmailService(
    IConfiguration configuration,
    IEmailSender emailSender) : IEmailService
{
    public Task SendReminderAsync(
        string email,
        string subject,
        string message) =>
        SendAsync(email, subject, message);

    public Task SendPasswordResetAsync(string email, string link) =>
        SendAsync(
            email,
            "Reset your My Life Admin password",
            $"""
            Someone asked to reset the password for your My Life Admin account.

            Choose a new password here:
            {link}

            The link works once and for {PasswordResetService.LinkLifetime.TotalMinutes:0} minutes. If you did not ask for this, ignore this email.
            """);

    public Task SendPriceChangeAsync(string email, PriceWatch watch)
    {
        var change = watch.Price < watch.NotifiedPrice ? "down" : "up";
        var newPrice = PriceText.Format(watch.Price, watch.Currency);

        return SendAsync(
            email,
            $"Price {change} to {newPrice}: {watch.Title}",
            $"""
            The price of a product you watch has gone {change}.

            {watch.Title}
            Before: {PriceText.Format(watch.NotifiedPrice, watch.Currency)}
            Now: {newPrice}

            {watch.Url}
            """);
    }

    private async Task SendAsync(string email, string subject, string message)
    {
        var fromEmail = configuration["Email:FromEmail"];

        using var mailMessage = new MailMessage
        {
            From = new MailAddress(fromEmail!),
            Subject = subject,
            Body = message,
            IsBodyHtml = false
        };

        mailMessage.To.Add(email);

        await emailSender.SendAsync(mailMessage);
    }
}