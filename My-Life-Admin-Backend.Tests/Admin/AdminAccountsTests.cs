using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using My_Life_Admin.Ai;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Prices;

namespace MyLife_Admin.Tests.Admin;

public sealed class AdminAccountsTests : IDisposable
{
    private const string Key = "test-key-test-key-test-key-test-key";
    private const string Password = "CorrectHorse1!";

    // What FillAsync saves, in the order of CountRowsAsync. The document creates an event of its own.
    private static readonly int[] FilledRows = [1, 2, 1, 2, 1, 1, 1, 1];

    private readonly string _directory = Directory.CreateTempSubdirectory("mylife-accounts-").FullName;
    private readonly FakeAi _ai = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _admin;

    public AdminAccountsTests()
    {
        var port = FreePort();
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Development");

            // Development reads the developer's user secrets. A space turns them off.
            foreach (var name in new[]
            {
                "DATABASE_URL", "ClientIpHeader", "FileStorage:ConnectionString", "Registration:Code",
                "Email:SmtpHost", "Email:Password", "DocumentIntelligence:Endpoint", "DocumentIntelligence:ApiKey"
            })
            {
                host.UseSetting(name, " ");
            }

            host.UseSetting("ConnectionStrings:SqliteConnection", $"Data Source={Path.Combine(_directory, "test.db")};Pooling=False");
            host.UseSetting("FileStorage:LocalRootPath", UploadsPath);
            host.UseSetting("Jwt:SigningKey", "test-only-signing-key-test-only-signing-key");
            host.UseSetting("Ai:Endpoint", "https://ai.invalid");
            host.UseSetting("Ai:ApiKey", "test");
            host.UseSetting("Ai:Deployment", "test");
            host.UseSetting("LocalOcr:Enabled", "false");
            host.UseSetting("ADMIN_API_KEY", Key);
            host.UseSetting("ADMIN_API_PORT", port.ToString());
            host.ConfigureTestServices(services => services
                .AddSingleton<IAiChatClient>(_ai)
                .AddSingleton(Mock.Of<IPriceReader>(r =>
                    r.ReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()) ==
                    Task.FromResult(new PriceReading("Mixer", 490m, "SEK")))));
        });
        _app.StartServer();
        _admin = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/admin/v1/") };
        _admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Key);
    }

    private string UploadsPath => Path.Combine(_directory, "uploads");

    public void Dispose()
    {
        _admin.Dispose();
        _app.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task Accounts_ShowsEmailTimeAndSize_NewestFirst()
    {
        Assert.Equal("[]", await _admin.GetStringAsync("accounts"));
        var (_, anna) = await RegisterAsync("anna@example.com");
        await FillAsync(anna);
        var (boId, _) = await RegisterAsync("bo@example.com");

        var text = await _admin.GetStringAsync("accounts");

        var accounts = JsonDocument.Parse(text).RootElement;
        Assert.Equal(["bo@example.com", "anna@example.com"], accounts.EnumerateArray().Select(a => a.GetProperty("name").GetString()!));
        Assert.Equal([0L, 5L], accounts.EnumerateArray().Select(a => a.GetProperty("storageBytes").GetInt64()));
        Assert.Equal(boId.ToString(), accounts[0].GetProperty("id").GetString());
        Assert.EndsWith("Z", accounts[0].GetProperty("createdAt").GetString());
        Assert.Equal(["id", "name", "createdAt", "storageBytes"], accounts[0].EnumerateObject().Select(p => p.Name));
        Assert.DoesNotContain("Secret", text);
    }

    [Fact]
    public async Task Accounts_WrongKey_IsRefused()
    {
        var (id, anna) = await RegisterAsync("anna@example.com");
        _admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.GetAsync("accounts")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.DeleteAsync($"accounts/{id}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await anna.GetAsync("/api/settings")).StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesEverythingOfTheAccountAndNothingElse()
    {
        var (annaId, anna) = await RegisterAsync("anna@example.com");
        var (boId, bo) = await RegisterAsync("bo@example.com");
        await FillAsync(anna);
        await FillAsync(bo);
        Assert.Equal(FilledRows, await CountRowsAsync(annaId));
        var boFile = await QueryAsync(db => db.Documents.Where(d => d.UserId == boId).Select(d => d.FilePath).SingleAsync());

        await DeleteAsync(annaId);

        Assert.All(await CountRowsAsync(annaId), count => Assert.Equal(0, count));
        Assert.Equal(FilledRows, await CountRowsAsync(boId));
        Assert.Equal(boFile, Path.GetFileName(Assert.Single(Directory.GetFiles(UploadsPath))));
        Assert.Equal(2, await QueryAsync(db => db.AiUsage.Where(u => u.UserId == AiUsage.WholeApp).SumAsync(u => u.Requests)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await anna.GetAsync("/api/documents")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("anna@example.com")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bo.GetAsync("/api/documents")).StatusCode);

        await DeleteAsync(annaId);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("999")]
    [InlineData("99999999999999999999")]
    [InlineData("anna@example.com")]
    public async Task Delete_UnknownId_ChangesNothing(string id)
    {
        var (annaId, anna) = await RegisterAsync("anna@example.com");
        await FillAsync(anna);

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"accounts/{id}")).StatusCode);

        Assert.Equal(FilledRows, await CountRowsAsync(annaId));
        Assert.Equal(1, await QueryAsync(db => db.AiUsage.CountAsync(u => u.UserId == AiUsage.WholeApp)));
    }

    [Fact]
    public async Task Delete_NewAccountWithTheSameEmail_StartsEmptyAndIsClosedToTheOldLogin()
    {
        var (oldId, oldClient) = await RegisterAsync("anna@example.com");
        await FillAsync(oldClient);
        await DeleteAsync(oldId);

        var (newId, newClient) = await RegisterAsync("anna@example.com");

        Assert.NotEqual(oldId, newId);
        Assert.Equal("[]", await newClient.GetStringAsync("/api/documents"));
        Assert.Equal(1, (await CountRowsAsync(newId)).Sum());
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldClient.GetAsync("/api/documents")).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Delete_DuringARequest_SavesNothingForTheRemovedAccount(bool stopsWhenAborted)
    {
        var (id, anna) = await RegisterAsync("anna@example.com");
        var documentId = await FillAsync(anna);
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        _ai.BeforeAnswer = async token =>
        {
            started.SetResult();
            await release.Task.WaitAsync(stopsWhenAborted ? token : CancellationToken.None);
        };
        var chat = anna.PostAsJsonAsync("/api/chat", new { message = "Hi", documentId });
        await started.Task;

        var delete = _admin.DeleteAsync($"accounts/{id}");
        await Assert.ThrowsAnyAsync<Exception>(() => chat);

        if (!stopsWhenAborted)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anna.GetAsync("/api/documents")).StatusCode);
            Assert.False(delete.IsCompleted);
            release.SetResult();
        }

        Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);
        Assert.All(await CountRowsAsync(id), count => Assert.Equal(0, count));
        Assert.Empty(Directory.GetFiles(UploadsPath));
    }

    [Fact]
    public async Task Delete_OneFileCannotBeRemoved_RemovesTheRestAndReportsIt()
    {
        var (id, anna) = await RegisterAsync("anna@example.com");
        await QueryAsync(async db =>
        {
            db.Documents.Add(new Document { UserId = id, Title = "Broken", FilePath = "../outside" });
            return await db.SaveChangesAsync();
        });
        await FillAsync(anna);

        Assert.Equal(HttpStatusCode.InternalServerError, (await _admin.DeleteAsync($"accounts/{id}")).StatusCode);

        Assert.All(await CountRowsAsync(id), count => Assert.Equal(0, count));
        Assert.Empty(Directory.GetFiles(UploadsPath));
        await DeleteAsync(id);
    }

    private async Task<(int Id, HttpClient Client)> RegisterAsync(string email)
    {
        var client = _app.CreateClient();
        var registered = await client.PostAsJsonAsync("/api/auth/register", new { name = "Test", email, password = Password });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);

        var login = await (await LoginAsync(email)).Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.GetProperty("token").GetString());
        return (login.GetProperty("id").GetInt32(), client);
    }

    private Task<HttpResponseMessage> LoginAsync(string email) =>
        _app.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = Password });

    // Saves something in every table that belongs to an account.
    private static async Task<int> FillAsync(HttpClient client)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Secret title"), "Title" },
            { new StringContent("2030-01-01"), "ExpiryDate" },
            { new ByteArrayContent([1, 2, 3, 4, 5]), "File", "secret.pdf" }
        };
        var documentId = await ReadIdAsync(await client.PostAsync("/api/documents", form));
        var eventId = await ReadIdAsync(await client.PostAsJsonAsync(
            "/api/events", new { title = "Secret event", category = "", eventDate = "2030-01-01T00:00:00Z", documentId }));
        await ReadIdAsync(await client.PostAsJsonAsync(
            "/api/reminders", new { eventId, documentId, reminderDate = "2030-01-01T00:00:00Z" }));
        Assert.True((await client.PostAsJsonAsync("/api/chat", new { message = "Secret question", documentId })).IsSuccessStatusCode);
        await ReadIdAsync(await client.PostAsJsonAsync("/api/prices", new { url = "https://shop.example/mixer" }));
        Assert.True((await client.PutAsJsonAsync("/api/settings", new { darkMode = true, emailNotifications = true })).IsSuccessStatusCode);
        return documentId;
    }

    private static async Task<int> ReadIdAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task DeleteAsync(int id) =>
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"accounts/{id}")).StatusCode);

    private Task<int[]> CountRowsAsync(int id) => QueryAsync(async db => new[]
    {
        await db.Users.CountAsync(u => u.Id == id),
        await db.Events.CountAsync(e => e.UserId == id),
        await db.Documents.CountAsync(d => d.UserId == id),
        await db.ChatMessages.CountAsync(m => m.UserId == id),
        await db.Reminders.CountAsync(r => r.UserId == id),
        await db.UserSettings.CountAsync(s => s.UserId == id),
        await db.AiUsage.CountAsync(u => u.UserId == id),
        await db.PriceWatches.CountAsync(w => w.UserId == id)
    });

    private async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class FakeAi : IAiChatClient
    {
        public Func<CancellationToken, Task> BeforeAnswer { get; set; } = _ => Task.CompletedTask;

        public async Task<string> GetReplyAsync(IReadOnlyList<ChatMessage> conversation, CancellationToken cancellationToken = default)
        {
            await BeforeAnswer(cancellationToken);
            return "Secret answer";
        }
    }
}
