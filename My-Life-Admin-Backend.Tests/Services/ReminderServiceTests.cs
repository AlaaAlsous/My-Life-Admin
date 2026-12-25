using Moq;
using My_Life_Admin.Models;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public class ReminderServiceTests
{
    private const int UserId = 1;
    private const int OwnEventId = 3;
    private const int OwnDocumentId = 4;
    private const int OtherUsersId = 99;

    private static ReminderService CreateService(IReminderRepository repository)
    {
        var events = new Mock<IEventRepository>();
        events.Setup(r => r.GetByIdAndUserIdAsync(OwnEventId, UserId)).ReturnsAsync(new Event());

        var documents = new Mock<IDocumentRepository>();
        documents.Setup(r => r.GetByIdForUserAsync(OwnDocumentId, UserId)).ReturnsAsync(new Document());

        return new ReminderService(repository, events.Object, documents.Object);
    }

    [Theory]
    [InlineData(OtherUsersId, null, ReminderService.EventNotFoundError)]
    [InlineData(null, OtherUsersId, ReminderService.DocumentNotFoundError)]
    [InlineData(OwnEventId, OtherUsersId, ReminderService.DocumentNotFoundError)]
    public async Task AddAsync_LinkToAnotherUsersData_ThrowsWithoutSaving(int? eventId, int? documentId, string message)
    {
        var repository = new FakeReminderRepository();

        var error = await Assert.ThrowsAsync<ArgumentException>(() => CreateService(repository).AddAsync(
            new Reminder { UserId = UserId, EventId = eventId, DocumentId = documentId }));

        Assert.Equal(message, error.Message);
        Assert.Empty(repository.Reminders);
    }

    [Theory]
    [InlineData(OtherUsersId, null)]
    [InlineData(null, OtherUsersId)]
    public async Task UpdateAsync_LinkToAnotherUsersData_ThrowsWithoutChanging(int? eventId, int? documentId)
    {
        var repository = new FakeReminderRepository();
        repository.Reminders.Add(new Reminder { Id = 1, UserId = UserId, EventId = OwnEventId });

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService(repository).UpdateAsync(
            1, UserId, new Reminder { EventId = eventId, DocumentId = documentId }));

        var stored = Assert.Single(repository.Reminders);
        Assert.Equal(OwnEventId, stored.EventId);
        Assert.Null(stored.DocumentId);
    }

    [Fact]
    public async Task GetPendingAsync_ReturnsOnlyPendingRemindersForUser()
    {
        var repository = new FakeReminderRepository();

        repository.Reminders.Add(new Reminder
        {
            Id = 1,
            UserId = UserId,
            Status = ReminderStatus.Pending
        });

        repository.Reminders.Add(new Reminder
        {
            Id = 2,
            UserId = UserId,
            Status = ReminderStatus.Sent
        });

        repository.Reminders.Add(new Reminder
        {
            Id = 3,
            UserId = 2,
            Status = ReminderStatus.Pending
        });

        var service = CreateService(repository);

        var result = (await service.GetPendingAsync(UserId)).ToList();

        Assert.Single(result);
        Assert.Equal(1, result[0].Id);
    }

    [Fact]
    public async Task MarkAsSentAsync_ExistingReminder_SetsStatusAndSentAt()
    {
        var repository = new FakeReminderRepository();

        repository.Reminders.Add(new Reminder
        {
            Id = 1,
            UserId = UserId,
            ReminderDate = DateTime.UtcNow,
            Status = ReminderStatus.Pending
        });

        var service = CreateService(repository);

        var result = await service.MarkAsSentAsync(1, UserId);

        Assert.NotNull(result);
        Assert.Equal(ReminderStatus.Sent, result.Status);
        Assert.NotNull(result.SentAt);
        Assert.Equal(
            ReminderStatus.Sent,
            repository.Reminders.Single().Status);
    }

    [Fact]
    public async Task MarkAsSentAsync_UnknownId_ReturnsNull()
    {
        var service = CreateService(
            new FakeReminderRepository());

        var result = await service.MarkAsSentAsync(999, UserId);

        Assert.Null(result);
    }

    [Fact]
    public async Task MarkAsSkippedAsync_ExistingReminder_SetsSkippedWithoutSentAt()
    {
        var repository = new FakeReminderRepository();

        repository.Reminders.Add(new Reminder
        {
            Id = 1,
            UserId = UserId,
            ReminderDate = DateTime.UtcNow,
            Status = ReminderStatus.Pending
        });

        var service = CreateService(repository);

        var result = await service.MarkAsSkippedAsync(1, UserId);

        Assert.NotNull(result);
        Assert.Equal(ReminderStatus.Skipped, result.Status);
        Assert.Null(result.SentAt);
        Assert.Equal(
            ReminderStatus.Skipped,
            repository.Reminders.Single().Status);
    }

    [Fact]
    public async Task MarkAsSkippedAsync_UnknownId_ReturnsNull()
    {
        var service = CreateService(
            new FakeReminderRepository());

        var result = await service.MarkAsSkippedAsync(999, UserId);

        Assert.Null(result);
    }

    [Fact]
    public async Task MarkAsFailedAsync_RetriesWithLongerWaitsThenFails()
    {
        var repository = new FakeReminderRepository();
        repository.Reminders.Add(new Reminder { Id = 1, UserId = UserId });
        var service = CreateService(repository);

        foreach (var delay in ReminderService.RetryDelays)
        {
            var before = DateTime.UtcNow;
            var retried = await service.MarkAsFailedAsync(1, UserId);

            Assert.Equal(ReminderStatus.Pending, retried!.Status);
            Assert.InRange(retried.NextAttemptAt!.Value, before + delay, DateTime.UtcNow + delay);
        }

        var failed = await service.MarkAsFailedAsync(1, UserId);

        Assert.Equal(ReminderStatus.Failed, failed!.Status);
        Assert.Null(failed.NextAttemptAt);
    }

    [Fact]
    public async Task MarkAsSentAsync_AfterFailedAttempt_ClearsNextAttempt()
    {
        var repository = new FakeReminderRepository();
        repository.Reminders.Add(new Reminder { Id = 1, UserId = UserId });
        var service = CreateService(repository);

        await service.MarkAsFailedAsync(1, UserId);
        var sent = await service.MarkAsSentAsync(1, UserId);

        Assert.Equal(ReminderStatus.Sent, sent!.Status);
        Assert.Null(sent.NextAttemptAt);
    }

    [Theory]
    [InlineData(1, ReminderStatus.Pending, 0)]
    [InlineData(0, ReminderStatus.Failed, 6)]
    public async Task UpdateAsync_FailedReminder_IsSentAgainOnlyWithNewDate(
        int daysLater, ReminderStatus expectedStatus, int expectedAttempts)
    {
        var date = new DateTime(2026, 10, 1);
        var repository = new FakeReminderRepository();
        repository.Reminders.Add(new Reminder
        {
            Id = 1,
            UserId = UserId,
            ReminderDate = date,
            Status = ReminderStatus.Failed,
            FailedAttempts = 6
        });

        var result = await CreateService(repository).UpdateAsync(
            1, UserId, new Reminder { ReminderDate = date.AddDays(daysLater) });

        Assert.Equal(expectedStatus, result!.Status);
        Assert.Equal(expectedAttempts, result.FailedAttempts);
    }

    [Fact]
    public async Task AddAsync_AddsAndReturnsReminder()
    {
        var repository = new FakeReminderRepository();
        var service = CreateService(repository);

        var result = await service.AddAsync(new Reminder
        {
            Id = 1,
            UserId = UserId
        });

        Assert.Equal(1, result.Id);
        Assert.Equal(ReminderStatus.Pending, result.Status);
        Assert.Null(result.SentAt);
        Assert.Single(repository.Reminders);
    }

    [Fact]
    public async Task UpdateAsync_ExistingReminder_UpdatesAndReturns()
    {
        var repository = new FakeReminderRepository();

        repository.Reminders.Add(new Reminder
        {
            Id = 1,
            UserId = UserId,
            EventId = 2,
            ReminderDate = new DateTime(2026, 10, 1),
            Status = ReminderStatus.Pending
        });

        var service = CreateService(repository);

        var result = await service.UpdateAsync(
            1,
            UserId,
            new Reminder
            {
                EventId = 3,
                DocumentId = 4,
                ReminderDate = new DateTime(2026, 11, 1)
            });

        Assert.NotNull(result);
        Assert.Equal(3, result.EventId);
        Assert.Equal(4, result.DocumentId);
        Assert.Equal(
            new DateTime(2026, 11, 1),
            result.ReminderDate);

        Assert.Equal(ReminderStatus.Pending, result.Status);
        Assert.Equal(UserId, result.UserId);
    }

    [Fact]
    public async Task UpdateAsync_UnknownReminder_ReturnsNull()
    {
        var service = CreateService(
            new FakeReminderRepository());

        var result = await service.UpdateAsync(
            999,
            UserId,
            new Reminder
            {
                ReminderDate = DateTime.UtcNow
            });

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_ExistingReminder_ReturnsTrueAndRemoves()
    {
        var repository = new FakeReminderRepository();

        repository.Reminders.Add(new Reminder
        {
            Id = 1,
            UserId = UserId
        });

        var service = CreateService(repository);

        var result = await service.DeleteAsync(1, UserId);

        Assert.True(result);
        Assert.Empty(repository.Reminders);
    }

    [Fact]
    public async Task DeleteAsync_UnknownReminder_ReturnsFalse()
    {
        var service = CreateService(
            new FakeReminderRepository());

        var result = await service.DeleteAsync(999, UserId);

        Assert.False(result);
    }

    private sealed class FakeReminderRepository : IReminderRepository
    {
        public List<Reminder> Reminders { get; } = [];

        public Task<Reminder?> GetByIdAsync(int id) =>
            Task.FromResult(
                Reminders.FirstOrDefault(r => r.Id == id));

        public Task<IEnumerable<Reminder>> GetAllAsync() =>
            Task.FromResult<IEnumerable<Reminder>>(
                Reminders.ToList());

        public Task<IEnumerable<Reminder>> GetByUserIdAsync(int userId) =>
            Task.FromResult<IEnumerable<Reminder>>(
                Reminders
                    .Where(r => r.UserId == userId)
                    .ToList());

        public Task<Reminder?> GetByIdAndUserIdAsync(
            int id,
            int userId) =>
            Task.FromResult(
                Reminders.FirstOrDefault(r =>
                    r.Id == id &&
                    r.UserId == userId));

        public Task AddAsync(Reminder entity)
        {
            Reminders.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Reminder entity)
        {
        }

        public void Delete(Reminder entity) =>
            Reminders.Remove(entity);

        public Task SaveChangesAsync() =>
            Task.CompletedTask;

        public Task<IEnumerable<Reminder>> GetPendingAsync(int userId) =>
            Task.FromResult<IEnumerable<Reminder>>(
                Reminders
                    .Where(r =>
                        r.UserId == userId &&
                        r.Status == ReminderStatus.Pending)
                    .OrderBy(r => r.ReminderDate)
                    .ToList());

        public Task<IEnumerable<Reminder>> GetAllPendingAsync() =>
            Task.FromResult<IEnumerable<Reminder>>(
                Reminders
                    .Where(r => r.Status == ReminderStatus.Pending)
                    .OrderBy(r => r.ReminderDate)
                    .ToList());

        public Task<IEnumerable<Reminder>> GetByEventIdAsync(int eventId) =>
            Task.FromResult<IEnumerable<Reminder>>(
                Reminders.Where(r => r.EventId == eventId).ToList());

        public Task<IEnumerable<Reminder>> GetByDocumentIdAsync(int documentId) =>
            Task.FromResult<IEnumerable<Reminder>>(
                Reminders.Where(r => r.DocumentId == documentId).ToList());
    }
}