using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public class PasswordResetMailerTests
{
    private readonly Mock<IEmailService> _emailService = new();

    [Theory]
    [InlineData("https://life.example.com", "password", true)]
    [InlineData("", "password", false)]
    [InlineData("life.example.com", "password", false)]
    [InlineData("https://life.example.com", "", false)]
    public void IsAvailable_NeedsAddressAndEmail(string publicUrl, string password, bool expected)
    {
        Assert.Equal(expected, CreateMailer(publicUrl, password).IsAvailable);
    }

    [Fact]
    public async Task Send_TwiceInARow_SendsOneEmailPerAccount()
    {
        var sent = new List<(string Email, string Link)>();
        _emailService
            .Setup(e => e.SendPasswordResetAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string>((email, link) => { lock (sent) { sent.Add((email, link)); } })
            .Returns(Task.CompletedTask);

        var mailer = CreateMailer("https://life.example.com/", "password");
        mailer.Send(1, "anna@example.com", "token-1");
        mailer.Send(1, "anna@example.com", "token-2");
        mailer.Send(2, "bo@example.com", "token-3");

        await WaitForAsync(() => { lock (sent) { return sent.Count >= 2; } });
        await Task.Delay(50);

        Assert.Equal(2, sent.Count);
        Assert.Contains(("anna@example.com", "https://life.example.com/#reset=token-1"), sent);
        Assert.Contains(("bo@example.com", "https://life.example.com/#reset=token-3"), sent);
    }

    [Fact]
    public async Task Send_AfterFailedEmail_CanBeTriedAgain()
    {
        var calls = 0;
        _emailService
            .Setup(e => e.SendPasswordResetAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(() => Interlocked.Increment(ref calls) == 1
                ? Task.FromException(new InvalidOperationException("Email failed"))
                : Task.CompletedTask);

        var mailer = CreateMailer("https://life.example.com", "password");

        await WaitForAsync(() =>
        {
            mailer.Send(1, "anna@example.com", "token");
            return Volatile.Read(ref calls) >= 2;
        });

        Assert.Equal(2, calls);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }
    }

    private PasswordResetMailer CreateMailer(string publicUrl, string password)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PublicUrl"] = publicUrl,
                ["Email:SmtpHost"] = "smtp.example.com",
                ["Email:SmtpPort"] = "587",
                ["Email:Password"] = password,
                ["Email:FromEmail"] = "sender@example.com"
            })
            .Build();

        var environment = new Mock<IHostEnvironment>();
        environment.Setup(e => e.EnvironmentName).Returns(Environments.Production);

        var services = new ServiceCollection();
        services.AddScoped(_ => _emailService.Object);

        return new PasswordResetMailer(
            configuration,
            environment.Object,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PasswordResetMailer>.Instance);
    }
}
