using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using My_Life_Admin.Admin;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;
using My_Life_Admin.Storage;

namespace MyLife_Admin.Tests.Admin;

public sealed class AdminApiTests : IAsyncLifetime
{
    private const string Key = "test-key-test-key-test-key-test-key";
    private const string Password = "CorrectHorse1!";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"mylife-admin-{Guid.NewGuid():N}.db");
    private readonly int _port = FreePort();
    private readonly FakeTime _time = new();
    private readonly AiOptions _ai = new() { Endpoint = "https://ai.example.com", ApiKey = "test", Deployment = "test" };
    private readonly ServiceProvider _services;
    private readonly AdminApi _api;
    private readonly HttpClient _http;

    public AdminApiTests()
    {
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(o => o.UseSqlite($"Data Source={_databasePath};Pooling=False"))
            .AddOptions()
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(_ai))
            .Configure<RegistrationOptions>(o => o.Code = "family")
            .AddLogging()
            .AddSingleton<TimeProvider>(_time)
            .AddSingleton<AccountSessions>()
            .AddSingleton(Mock.Of<IFileStorage>())
            .AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>()
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IInviteRepository, InviteRepository>()
            .AddScoped<IAppSettingsStore, AppSettingsStore>()
            .AddScoped<IRegisterService, RegisterService>()
            .AddScoped<AdminService>()
            .BuildServiceProvider();
        _api = CreateApi(Key);
        _http = new HttpClient { BaseAddress = new Uri($"http://localhost:{_port}/admin/v1/") };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Key);
    }

    public async Task InitializeAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        await _api.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _api.StopAsync(CancellationToken.None);
        await _services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong")]
    [InlineData(Key + "x")]
    public async Task Request_WrongKey_IsRefused(string? key)
    {
        _http.DefaultRequestHeaders.Authorization = key is null ? null : new AuthenticationHeaderValue("Bearer", key);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("missing")).StatusCode);
    }

    [Fact]
    public async Task Start_ShortKey_Throws() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateApi("short").StartAsync(CancellationToken.None));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Start_NoKey_DoesNotListen(string? key)
    {
        var port = FreePort();
        var api = CreateApi(key, port);
        await api.StartAsync(CancellationToken.None);

        using var client = new TcpClient();
        await Assert.ThrowsAnyAsync<SocketException>(() => client.ConnectAsync(IPAddress.Loopback, port));
        await api.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Status_NothingSaved_ShowsConfigurationAndUsage()
    {
        var now = _time.Now.UtcDateTime;
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var old = new User { Name = "Anna", Email = "anna@example.com", CreatedAt = now.AddDays(-8) };
            var recent = new User { Name = "Bo", Email = "bo@example.com", CreatedAt = now.AddDays(-6) };
            db.Users.AddRange(old, recent);
            await db.SaveChangesAsync();
            db.Documents.AddRange(
                new Document { UserId = old.Id, FileSize = 100 },
                new Document { UserId = old.Id, FileSize = 50 },
                new Document { UserId = recent.Id, FileSize = null });
            db.AiUsage.AddRange(
                new AiUsage { Day = DateOnly.FromDateTime(now), UserId = AiUsage.WholeApp, Requests = 7 },
                new AiUsage { Day = DateOnly.FromDateTime(now), UserId = old.Id, Requests = 7 },
                new AiUsage { Day = DateOnly.FromDateTime(now.AddDays(-1)), UserId = AiUsage.WholeApp, Requests = 9 });
            await db.SaveChangesAsync();
        }

        var text = await _http.GetStringAsync("status");

        Assert.Equal(
            """{"settings":{"registration":"code","storagePerUserBytes":52428800,"storageTotalBytes":5368709120,"aiPerUser":10,"aiTotal":45,"aiPaused":false},"usage":{"accounts":2,"newAccounts":1,"storageBytes":150,"largestUserBytes":150,"aiToday":7}}""",
            text);
    }

    [Fact]
    public async Task Status_EmptyAppWithoutAi_HasNoAiValues()
    {
        _ai.ApiKey = null;

        var status = await ReadAsync(await _http.GetAsync("status"));

        Assert.Equal(JsonValueKind.Null, status.GetProperty("settings").GetProperty("aiPerUser").ValueKind);
        Assert.Equal(JsonValueKind.Null, status.GetProperty("usage").GetProperty("aiToday").ValueKind);
        Assert.Equal(0, status.GetProperty("usage").GetProperty("largestUserBytes").GetInt64());
        await AssertErrorAsync(await PatchAsync("""{"aiPaused":true}"""), AdminService.UnsupportedError);
    }

    [Fact]
    public async Task Settings_Changed_KeepsTheRestAndIsSaved()
    {
        Assert.Equal(HttpStatusCode.OK, (await PatchAsync("""{"registration":"closed"}""")).StatusCode);

        var saved = await ReadAsync(await PatchAsync("""{"aiPerUser":20,"aiTotal":60,"aiPaused":true,"storagePerUserBytes":1024}"""));

        Assert.Equal("closed", saved.GetProperty("registration").GetString());
        Assert.Equal(5368709120, saved.GetProperty("storageTotalBytes").GetInt64());
        var status = await ReadAsync(await _http.GetAsync("status"));
        Assert.Equal(saved.ToString(), status.GetProperty("settings").ToString());
    }

    [Theory]
    [InlineData("""{"registration":"open","aiPerUser":0}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","aiPerUser":46}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","aiPerUser":null}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","aiTotal":99999999999}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","storagePerUserBytes":1.5}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","storageTotalBytes":1024}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","aiPaused":"yes"}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"OPEN"}""", AdminService.InvalidError)]
    [InlineData("""{"registration":"open","matches":1}""", AdminService.UnsupportedError)]
    [InlineData("[]", AdminService.InvalidError)]
    [InlineData("null", AdminService.InvalidError)]
    [InlineData("{", AdminService.InvalidError)]
    [InlineData("", AdminService.InvalidError)]
    public async Task Settings_Invalid_ChangesNothing(string body, string error)
    {
        await AssertErrorAsync(await PatchAsync(body), error);

        var status = await ReadAsync(await _http.GetAsync("status"));
        Assert.Equal("code", status.GetProperty("settings").GetProperty("registration").GetString());
    }

    [Fact]
    public async Task Invite_WorksOnceAndIsNeverListedWithItsCode()
    {
        var code = await CreateInviteAsync(" Anna ");
        Assert.Matches("^([2-9A-HJ-NP-Z]{5}-){3}[2-9A-HJ-NP-Z]{5}$", code);

        Assert.True((await RegisterAsync("anna@example.com", code.ToLowerInvariant().Replace("-", " "))).Succeeded);
        Assert.Equal(RegisterService.InvalidCodeError, (await RegisterAsync("bo@example.com", code)).Message);

        var text = await _http.GetStringAsync("invites");
        var invite = Assert.Single(JsonDocument.Parse(text).RootElement.EnumerateArray());
        Assert.Equal("Anna", invite.GetProperty("note").GetString());
        Assert.EndsWith("Z", invite.GetProperty("usedAt").GetString());
        Assert.DoesNotContain(code, text);
    }

    [Fact]
    public async Task Invite_EmailTaken_KeepsTheCode()
    {
        Assert.True((await RegisterAsync("anna@example.com", "family")).Succeeded);
        var code = await CreateInviteAsync("");

        Assert.Equal(RegisterError.EmailAlreadyExists, (await RegisterAsync("anna@example.com", code)).Error);

        Assert.True((await RegisterAsync("bo@example.com", code)).Succeeded);
    }

    [Fact]
    public async Task Invite_AccountCannotBeSaved_KeepsTheCode()
    {
        Assert.True((await RegisterAsync("anna@example.com", "family")).Succeeded);
        var code = await CreateInviteAsync("");

        await using (var scope = _services.CreateAsyncScope())
        {
            var duplicate = new User { Name = "Anna", Email = "anna@example.com", PasswordHash = "hash" };
            await Assert.ThrowsAsync<DbUpdateException>(() => scope.ServiceProvider
                .GetRequiredService<IInviteRepository>().TryAddUserAsync(duplicate, InviteCode.Hash(code)));
        }

        Assert.True((await RegisterAsync("bo@example.com", code)).Succeeded);
    }

    [Fact]
    public async Task Invite_UsedByManyAtOnce_CreatesOneAccount()
    {
        var code = await CreateInviteAsync("");

        var results = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(i => Task.Run(() => RegisterAsync($"user{i}@example.com", code))));

        Assert.Single(results, r => r.Succeeded);
        var status = await ReadAsync(await _http.GetAsync("status"));
        Assert.Equal(1, status.GetProperty("usage").GetProperty("accounts").GetInt32());
    }

    [Fact]
    public async Task Invite_ExpiredOrRemoved_StopsWorking()
    {
        var removed = await CreateInviteAsync("");
        var id = (await ReadAsync(await _http.GetAsync("invites")))[0].GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"invites/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"invites/{id}")).StatusCode);
        Assert.False((await RegisterAsync("anna@example.com", removed)).Succeeded);

        var expired = await CreateInviteAsync("");
        _time.Now = _time.Now.AddDays(7);
        Assert.False((await RegisterAsync("anna@example.com", expired)).Succeeded);
    }

    [Theory]
    [InlineData("""{"note":5}""")]
    [InlineData("""{"note":"a\u0000b"}""")]
    [InlineData("""{"note":"1234567890123456789012345678901234567890123456789012345678901"}""")]
    [InlineData("[]")]
    public async Task Invite_InvalidNote_IsRefused(string body) =>
        await AssertErrorAsync(await _http.PostAsync("invites", Json(body)), AdminService.InvalidError);

    [Fact]
    public async Task Settings_Open_LetsAnyoneRegister()
    {
        await PatchAsync("""{"registration":"open"}""");

        Assert.True((await RegisterAsync("anna@example.com", null)).Succeeded);
    }

    private AdminApi CreateApi(string? key, int? port = null) => new(
        _services.GetRequiredService<IServiceScopeFactory>(),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ADMIN_API_KEY"] = key,
            ["ADMIN_API_PORT"] = (port ?? _port).ToString()
        }).Build(),
        NullLoggerFactory.Instance);

    private async Task<RegisterResult> RegisterAsync(string email, string? code)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRegisterService>()
            .RegisterAsync("Test", email, Password, code);
    }

    private async Task<string> CreateInviteAsync(string note)
    {
        var response = await _http.PostAsync("invites", Json(JsonSerializer.Serialize(new { note })));
        return (await ReadAsync(response)).GetProperty("code").GetString()!;
    }

    private Task<HttpResponseMessage> PatchAsync(string body) => _http.PatchAsync("settings", Json(body));

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, string error)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal($$"""{"error":"{{error}}"}""", await response.Content.ReadAsStringAsync());
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class FakeTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
