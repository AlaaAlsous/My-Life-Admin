using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public class SmtpEmailSenderTests
{
    [Fact]
    public async Task SendAsync_ServerNeverAnswers_GivesUp()
    {
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Email:SmtpHost"] = "127.0.0.1",
                ["Email:SmtpPort"] = ((IPEndPoint)silentServer.LocalEndpoint).Port.ToString()
            })
            .Build();

        var sender = new SmtpEmailSender(configuration) { Timeout = TimeSpan.FromMilliseconds(200) };
        using var message = new MailMessage("from@example.com", "to@example.com", "Subject", "Body");

        var error = await Record.ExceptionAsync(
            () => sender.SendAsync(message).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.NotNull(error);
        Assert.IsNotType<TimeoutException>(error);
    }
}
