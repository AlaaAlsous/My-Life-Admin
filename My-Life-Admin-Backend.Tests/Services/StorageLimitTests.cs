using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyLife_Admin.Tests;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;
using My_Life_Admin.Storage;

namespace My_Life_Admin.Tests.Services;

public sealed class StorageLimitTests : IDisposable
{
    private const int Megabyte = 1024 * 1024;

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"mylife-storage-{Guid.NewGuid():N}.db");
    private readonly Mock<IFileStorage> _storageMock = new();
    private readonly UploadLock _uploadLock = new();
    private readonly FileStorageOptions _options = new() { MaxMegabytesPerUser = 2 };
    private readonly int _userId;
    private readonly int _otherUserId;

    public StorageLimitTests()
    {
        _storageMock
            .Setup(s => s.SaveAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await Task.Delay(20);
                return $"{Guid.NewGuid():N}.pdf";
            });

        using var db = CreateContext();
        db.Database.EnsureCreated();
        var user = new User { Name = "Anna", Email = "anna@example.com", PasswordHash = "hash" };
        var other = new User { Name = "Bo", Email = "bo@example.com", PasswordHash = "hash" };
        db.Users.AddRange(user, other);
        db.SaveChanges();
        _userId = user.Id;
        _otherUserId = other.Id;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    [Fact]
    public async Task CreateAsync_SimultaneousUploads_NeverPassTheLimit()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => TryUploadAsync(_userId))));

        Assert.Equal(2, results.Count(saved => saved));
        await using var db = CreateContext();
        Assert.Equal(2, await db.Documents.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_StorageFull_WorksForOthersAndAfterDelete()
    {
        Assert.True(await TryUploadAsync(_userId));
        Assert.True(await TryUploadAsync(_userId));
        Assert.False(await TryUploadAsync(_userId));

        Assert.True(await TryUploadAsync(_otherUserId));

        await using (var db = CreateContext())
        {
            var document = await db.Documents.FirstAsync(d => d.UserId == _userId);
            Assert.True(await CreateService(db).DeleteAsync(document.Id, _userId));
        }

        Assert.True(await TryUploadAsync(_userId));
    }

    [Fact]
    public async Task CreateAsync_AppStorageFull_StopsEveryoneAndTellsWhy()
    {
        _options.MaxMegabytesTotal = 3;
        Assert.True(await TryUploadAsync(_userId));
        Assert.True(await TryUploadAsync(_userId));
        Assert.True(await TryUploadAsync(_otherUserId));

        await using var db = CreateContext();
        var document = new Document { UserId = _otherUserId, Title = "Policy", FileName = "policy.pdf" };
        var error = await Assert.ThrowsAsync<StorageLimitException>(
            () => CreateService(db).CreateAsync(document, new MemoryStream(new byte[1])));

        Assert.Equal(StorageLimitException.AppLimitMessage, error.Message);
    }

    [Fact]
    public async Task CreateAsync_LimitLowered_KeepsFilesButSavesNoMore()
    {
        Assert.True(await TryUploadAsync(_userId));
        await using (var db = CreateContext())
        {
            await TestSettings.Store(db, _options).TryChangeAsync(s =>
            {
                s.StoragePerUserBytes = Megabyte / 2;
                return true;
            });
        }

        Assert.False(await TryUploadAsync(_userId));

        await using var check = CreateContext();
        Assert.Equal(1, await check.Documents.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_SimultaneousUploadsByDifferentUsers_NeverPassTheAppLimit()
    {
        _options.MaxMegabytesTotal = 3;

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            Task.Run(() => TryUploadAsync(i % 2 == 0 ? _userId : _otherUserId))));

        Assert.Equal(3, results.Count(saved => saved));
    }

    [Fact]
    public async Task CreateAsync_DefaultAppLimit_IsFiveGigabytes()
    {
        await using (var db = CreateContext())
        {
            db.Documents.Add(new Document
            {
                UserId = _otherUserId,
                Title = "Large",
                FileName = "large.pdf",
                FileSize = 5119L * Megabyte
            });
            await db.SaveChangesAsync();
        }

        Assert.True(await TryUploadAsync(_userId));
        Assert.False(await TryUploadAsync(_userId));
    }

    [Fact]
    public async Task Backfill_OldDocuments_SavesSizeOnce()
    {
        _storageMock
            .Setup(s => s.OpenReadAsync("old.pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(new byte[2 * Megabyte]));
        await using var db = CreateContext();
        db.Documents.AddRange(
            new Document { UserId = _userId, Title = "Old", FileName = "old.pdf", FilePath = "old.pdf" },
            new Document { UserId = _userId, Title = "Missing", FileName = "missing.pdf", FilePath = "missing.pdf" },
            new Document { UserId = _userId, Title = "No file", FileName = "none.pdf", FilePath = "" });
        await db.SaveChangesAsync();
        var backfill = new DocumentSizeBackfill(db, _storageMock.Object, NullLogger<DocumentSizeBackfill>.Instance);

        Assert.Equal(3, await backfill.RunAsync());
        Assert.Equal(0, await backfill.RunAsync());

        Assert.Equal(2 * Megabyte, await new DocumentRepository(db).GetStoredBytesAsync(_userId));
        Assert.False(await TryUploadAsync(_userId));
    }

    private async Task<bool> TryUploadAsync(int userId)
    {
        await using var db = CreateContext();
        var document = new Document { UserId = userId, Title = "Policy", FileName = "policy.pdf" };

        try
        {
            await CreateService(db).CreateAsync(document, new MemoryStream(new byte[Megabyte]));
            return true;
        }
        catch (StorageLimitException)
        {
            return false;
        }
    }

    private DocumentService CreateService(ApplicationDbContext db) => new(
        new DocumentRepository(db),
        _storageMock.Object,
        new DocumentEventSynchronizer(new EventRepository(db), new ReminderRepository(db)),
        new ReminderRepository(db),
        _uploadLock,
        TestSettings.Store(db, _options));

    private ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={_databasePath};Pooling=False")
            .Options);
}
