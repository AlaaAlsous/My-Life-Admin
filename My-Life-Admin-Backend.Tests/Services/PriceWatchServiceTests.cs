using System.Net.Mail;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Prices;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public sealed class PriceWatchServiceTests : IDisposable
{
    private const string Url = "https://shop.example/mixer";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTime _time = new();
    private readonly FakeReader _reader = new();
    private readonly FakeMail _mail = new();
    private readonly PriceWatchRepository _repository;
    private readonly PriceWatchService _service;
    private readonly int _userId;

    public PriceWatchServiceTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.Migrate();
        _userId = AddUser("anna@example.com");

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Email:FromEmail"] = "app@example.com" })
            .Build();
        _repository = new PriceWatchRepository(_db);
        _service = new PriceWatchService(
            _repository,
            _reader,
            new EmailService(configuration, _mail),
            Microsoft.Extensions.Options.Options.Create(new PriceWatchOptions { MaxPerUser = 2 }),
            _time,
            NullLogger<PriceWatchService>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Theory]
    [InlineData(400, "Price down to 400 SEK: Mixer")]
    [InlineData(1500.5, "Price up to 1,500.50 SEK: Mixer")]
    public async Task ProcessAsync_ChangedPrice_SendsOneEmail(decimal newPrice, string subject)
    {
        await AddAsync();
        await ProcessAsync();
        Assert.Empty(_mail.Sent);

        _reader.Price = newPrice;
        await ProcessAsync(hours: 6);
        await ProcessAsync(hours: 6);

        var (to, sentSubject, body) = Assert.Single(_mail.Sent);
        Assert.Equal("anna@example.com", to);
        Assert.Equal(subject, sentSubject);
        Assert.Contains("Before: 500 SEK", body);
        Assert.Contains(Url, body);

        var watch = Assert.Single(await _service.GetByUserIdAsync(_userId));
        Assert.Equal(newPrice, watch.Price);
        Assert.Equal(500m, watch.PreviousPrice);
        Assert.Equal(_time.Now.AddHours(-6), watch.PriceChangedAt);
        Assert.Null(watch.NotifyAt);
    }

    [Fact]
    public async Task ProcessAsync_BeforeTheNextCheck_DoesNotReadThePage()
    {
        await AddAsync();
        _reader.Reads = 0;

        await ProcessAsync(hours: 5);

        Assert.Equal(0, _reader.Reads);
    }

    [Fact]
    public async Task ProcessAsync_EmailFails_TriesAgainAfterAnHour()
    {
        await AddAsync();
        _reader.Price = 400;
        _mail.Fails = true;
        await ProcessAsync(hours: 6);
        _mail.Fails = false;

        await ProcessAsync();
        Assert.Empty(_mail.Sent);

        await ProcessAsync(hours: 1);
        Assert.Single(_mail.Sent);
    }

    [Fact]
    public async Task ProcessAsync_PriceGoesBackBeforeTheEmail_SendsNothing()
    {
        await AddAsync();
        _reader.Price = 400;
        _mail.Fails = true;
        await ProcessAsync(hours: 6);
        _mail.Fails = false;
        _reader.Price = 500;

        await ProcessAsync(hours: 6);

        Assert.Empty(_mail.Sent);
    }

    [Fact]
    public async Task ProcessAsync_PriceChangesWhileTheEmailIsSent_SendsTheNewPriceToo()
    {
        var watch = await AddAsync();
        _reader.Price = 400;
        _mail.BeforeSend = () => _repository.SaveReadingAsync(watch.Id, new PriceReading("Mixer", 300, "SEK"), _time.Now, _time.Now.AddHours(6));
        await ProcessAsync(hours: 6);
        _mail.BeforeSend = null;

        await ProcessAsync();

        Assert.Equal(["Price down to 400 SEK: Mixer", "Price down to 300 SEK: Mixer"], _mail.Sent.Select(m => m.Subject));
    }

    [Fact]
    public async Task ProcessAsync_EmailsTurnedOff_SendsNothingNowOrLater()
    {
        _db.UserSettings.Add(new UserSettings { UserId = _userId, EmailNotifications = false });
        await _db.SaveChangesAsync();
        await AddAsync();
        _reader.Price = 400;
        await ProcessAsync(hours: 6);

        await _db.UserSettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailNotifications, true));
        await ProcessAsync(hours: 6);

        Assert.Empty(_mail.Sent);
        Assert.Equal(400m, Assert.Single(await _service.GetByUserIdAsync(_userId)).Price);
    }

    [Fact]
    public async Task ProcessAsync_PageCannotBeRead_KeepsThePriceAndChecksTheOthers()
    {
        await AddAsync();
        await _service.AddAsync(_userId, "https://shop.example/bowl", default);
        _reader.Errors[Url] = new PriceReadException("No price.");
        _reader.Price = 400;

        await ProcessAsync(hours: 6);

        var mixer = (await _service.GetByUserIdAsync(_userId)).Single(w => w.Url == Url);
        Assert.Equal((500m, "No price."), (mixer.Price, mixer.LastError));
        Assert.Single(_mail.Sent);

        _reader.Errors.Clear();
        await ProcessAsync(hours: 6);

        Assert.Null((await _service.GetByUserIdAsync(_userId)).Single(w => w.Url == Url).LastError);
        Assert.Equal(2, _mail.Sent.Count);
    }

    [Fact]
    public async Task ProcessAsync_UnexpectedFault_DoesNotStopTheOthers()
    {
        await AddAsync();
        await _service.AddAsync(_userId, "https://shop.example/bowl", default);
        _reader.Errors[Url] = new InvalidOperationException();
        _reader.Price = 400;

        await ProcessAsync(hours: 6);

        Assert.Single(_mail.Sent);
    }

    [Fact]
    public async Task ProcessAsync_OtherCurrency_IsNotAChange()
    {
        await AddAsync();
        _reader.Price = 45;
        _reader.Currency = "EUR";

        await ProcessAsync(hours: 6);

        var watch = Assert.Single(await _service.GetByUserIdAsync(_userId));
        Assert.Equal((500m, "SEK", PriceWatchService.OtherCurrencyError), (watch.Price, watch.Currency, watch.LastError));
        Assert.Empty(_mail.Sent);
    }

    [Theory]
    [InlineData("Bowl", 500)]
    [InlineData("Mixer", 400)]
    public async Task ProcessAsync_RedirectedLink_OnlyCountsForTheSameProduct(string title, decimal expected)
    {
        await AddAsync();
        _reader.Price = 400;
        _reader.Title = title;
        _reader.IsRedirected = true;

        await ProcessAsync(hours: 6);

        var watch = Assert.Single(await _service.GetByUserIdAsync(_userId));
        Assert.Equal(expected, watch.Price);
        Assert.Equal(title == "Mixer" ? null : PriceWatchService.OtherProductError, watch.LastError);
        Assert.Equal(title == "Mixer" ? 1 : 0, _mail.Sent.Count);
    }

    [Fact]
    public async Task AddAsync_SameLinkTwiceAtOnce_SavesOne()
    {
        var saved = new List<PriceWatch>();
        var repository = new Mock<IPriceWatchRepository>();
        repository.Setup(r => r.GetByUserIdAsync(_userId)).Returns(async () =>
        {
            var found = saved.ToList();
            await Task.Delay(50);
            return found;
        });
        repository.Setup(r => r.AddAsync(It.IsAny<PriceWatch>())).Callback<PriceWatch>(saved.Add).Returns(Task.CompletedTask);
        PriceWatchService NewService() => new(
            repository.Object, _reader, Mock.Of<IEmailService>(),
            Microsoft.Extensions.Options.Options.Create(new PriceWatchOptions()), _time, NullLogger<PriceWatchService>.Instance);

        var adds = Enumerable.Range(0, 3).Select(_ => NewService().AddAsync(_userId, Url, default)).ToArray();
        await Assert.ThrowsAsync<ArgumentException>(() => Task.WhenAll(adds));

        Assert.Single(saved);
    }

    [Theory]
    [InlineData("  https://shop.example/mixer?a=1#reviews ", "https://shop.example/mixer?a=1")]
    [InlineData("shop.example/mixer", "https://shop.example/mixer")]
    [InlineData("http://shop.example/mixer", "http://shop.example/mixer")]
    public async Task AddAsync_Link_IsCleaned(string link, string url)
    {
        Assert.Equal(url, (await _service.AddAsync(_userId, link, default)).Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mixer")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://shop.example/mixer")]
    [InlineData("javascript://shop.example/%0Aalert(1)")]
    [InlineData("https://user:secret@shop.example/mixer")]
    public async Task AddAsync_InvalidLink_ThrowsWithoutReading(string? link)
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(() => _service.AddAsync(_userId, link, default));

        Assert.Equal(PriceWatchService.InvalidLinkError, error.Message);
        Assert.Equal(0, _reader.Reads);
    }

    [Fact]
    public async Task AddAsync_TooLongLink_Throws()
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddAsync(_userId, Url + "?a=" + new string('å', 700), default));

        Assert.Equal(PriceWatchService.TooLongLinkError, error.Message);
    }

    [Fact]
    public async Task AddAsync_SameLinkOrTooMany_Throws()
    {
        await AddAsync();
        Assert.Equal(PriceWatchService.AlreadyWatchedError, (await Assert.ThrowsAsync<ArgumentException>(AddAsync)).Message);

        await _service.AddAsync(_userId, "https://shop.example/2", default);
        Assert.Contains("up to 2", (await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddAsync(_userId, "https://shop.example/3", default))).Message);

        await _service.AddAsync(AddUser("bo@example.com"), Url, default);
    }

    [Fact]
    public async Task CheckAndDelete_WatchOfSomebodyElse_ChangesNothing()
    {
        var watch = await AddAsync();
        var other = AddUser("bo@example.com");
        _reader.Price = 400;

        Assert.Null(await _service.CheckAsync(watch.Id, other, default));
        await _service.DeleteAsync(watch.Id, other);
        Assert.Equal(500m, Assert.Single(await _service.GetByUserIdAsync(_userId)).Price);

        Assert.Equal(400m, (await _service.CheckAsync(watch.Id, _userId, default))?.Price);
        await _service.DeleteAsync(watch.Id, _userId);
        Assert.Empty(await _service.GetByUserIdAsync(_userId));
    }

    private Task<PriceWatch> AddAsync() => _service.AddAsync(_userId, Url, default);

    private async Task ProcessAsync(int hours = 0)
    {
        _time.Now = _time.Now.AddHours(hours);
        await _service.CheckDueAsync(default);
        await _service.SendChangesAsync(default);
    }

    private int AddUser(string email)
    {
        var user = new User { Name = "Test", Email = email, PasswordHash = "hash" };
        _db.Users.Add(user);
        _db.SaveChanges();
        return user.Id;
    }

    private sealed class FakeTime : TimeProvider
    {
        public DateTime Now { get; set; } = new(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeReader : IPriceReader
    {
        public decimal Price { get; set; } = 500;
        public string Currency { get; set; } = "SEK";
        public string Title { get; set; } = "Mixer";
        public bool IsRedirected { get; set; }
        public int Reads { get; set; }
        public Dictionary<string, Exception> Errors { get; } = [];

        public Task<PriceReading> ReadAsync(string url, CancellationToken cancellationToken)
        {
            Reads++;
            return Errors.TryGetValue(url, out var error)
                ? Task.FromException<PriceReading>(error)
                : Task.FromResult(new PriceReading(Title, Price, Currency, IsRedirected));
        }
    }

    private sealed class FakeMail : IEmailSender
    {
        public bool Fails { get; set; }
        public Func<Task>? BeforeSend { get; set; }
        public List<(string To, string Subject, string Body)> Sent { get; } = [];

        public async Task SendAsync(MailMessage message)
        {
            if (Fails)
            {
                throw new SmtpException();
            }

            await (BeforeSend?.Invoke() ?? Task.CompletedTask);
            Sent.Add((message.To[0].Address, message.Subject, message.Body));
        }
    }
}
