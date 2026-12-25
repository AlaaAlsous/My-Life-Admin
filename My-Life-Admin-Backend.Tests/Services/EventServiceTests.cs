using Moq;
using My_Life_Admin.Models;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public class EventServiceTests
{
    private const int UserId = 5;
    private const int OwnDocumentId = 9;
    private const int OtherUsersDocumentId = 99;

    private readonly FakeEventRepository _repository = new();
    private readonly Mock<IReminderRepository> _reminderRepositoryMock = new();
    private readonly EventService _service;

    public EventServiceTests()
    {
        _reminderRepositoryMock
            .Setup(r => r.GetByEventIdAsync(It.IsAny<int>()))
            .ReturnsAsync(new List<Reminder>());

        var documents = new Mock<IDocumentRepository>();
        documents.Setup(r => r.GetByIdForUserAsync(OwnDocumentId, UserId)).ReturnsAsync(new Document());

        _service = new EventService(_repository, _reminderRepositoryMock.Object, documents.Object);
    }

    [Fact]
    public async Task CreateAsync_AnotherUsersDocument_ThrowsWithoutSaving()
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateAsync(
            new Event { UserId = UserId, Title = "Mine", DocumentId = OtherUsersDocumentId }));

        Assert.Equal(EventService.DocumentNotFoundError, error.Message);
        Assert.Empty(_repository.Events);
    }

    [Fact]
    public async Task UpdateAsync_AnotherUsersDocument_ThrowsWithoutChanging()
    {
        _repository.Events.Add(new Event { Id = 1, UserId = UserId, Title = "Mine" });

        await Assert.ThrowsAsync<ArgumentException>(() => _service.UpdateAsync(
            1, UserId, new Event { Title = "Changed", DocumentId = OtherUsersDocumentId }));

        var stored = Assert.Single(_repository.Events);
        Assert.Equal("Mine", stored.Title);
        Assert.Null(stored.DocumentId);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_ValidEvent_AddsAndSaves()
    {
        var created = await _service.CreateAsync(new Event
        {
            UserId = UserId,
            Title = "Passport expires",
            EventDate = new DateTime(2027, 3, 5)
        });

        Assert.Contains(created, _repository.Events);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_BlankTitle_ThrowsAndDoesNotSave(string title)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateAsync(new Event
            {
                UserId = UserId,
                Title = title
            }));

        Assert.Empty(_repository.Events);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task GetBetweenAsync_ReturnsEventsInInterval()
    {
        _repository.Events.Add(new Event
        {
            Id = 1,
            UserId = UserId,
            Title = "In",
            EventDate = new DateTime(2026, 10, 5)
        });

        _repository.Events.Add(new Event
        {
            Id = 2,
            UserId = UserId,
            Title = "Out",
            EventDate = new DateTime(2026, 12, 5)
        });

        var result = await _service.GetBetweenAsync(
            UserId,
            new DateTime(2026, 10, 1),
            new DateTime(2026, 10, 31));

        Assert.Equal(["In"], result.Select(e => e.Title));
    }

    [Fact]
    public async Task GetBetweenAsync_EndBeforeStart_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetBetweenAsync(
                UserId,
                new DateTime(2026, 10, 31),
                new DateTime(2026, 10, 1)));
    }

    [Fact]
    public async Task GetForMonthAsync_CoversWholeMonthAndNothingElse()
    {
        _repository.Events.Add(new Event
        {
            Id = 1,
            UserId = UserId,
            Title = "FirstMoment",
            EventDate = new DateTime(2026, 10, 1, 0, 0, 0)
        });

        _repository.Events.Add(new Event
        {
            Id = 2,
            UserId = UserId,
            Title = "LastMoment",
            EventDate = new DateTime(2026, 10, 31, 23, 59, 59)
        });

        _repository.Events.Add(new Event
        {
            Id = 3,
            UserId = UserId,
            Title = "PreviousMonth",
            EventDate = new DateTime(2026, 9, 30, 23, 59, 59)
        });

        _repository.Events.Add(new Event
        {
            Id = 4,
            UserId = UserId,
            Title = "NextMonth",
            EventDate = new DateTime(2026, 11, 1, 0, 0, 0)
        });

        var result = await _service.GetForMonthAsync(UserId, 2026, 10);

        Assert.Equal(
            ["FirstMoment", "LastMoment"],
            result.Select(e => e.Title));
    }

    [Fact]
    public async Task GetForMonthAsync_InvalidMonth_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.GetForMonthAsync(UserId, 2026, 13));
    }

    [Fact]
    public async Task UpdateAsync_ExistingEvent_UpdatesFieldsAndSaves()
    {
        var existing = new Event
        {
            Id = 1,
            UserId = UserId,
            Title = "Old",
            Category = "Old",
            EventDate = new DateTime(2026, 1, 1)
        };

        _repository.Events.Add(existing);

        var updated = await _service.UpdateAsync(
            1,
            UserId,
            new Event
            {
                Title = "New",
                Description = "Details",
                Category = "Travel",
                EventDate = new DateTime(2026, 6, 1),
                DocumentId = 9
            });

        Assert.Same(existing, updated);
        Assert.Equal("New", existing.Title);
        Assert.Equal("Details", existing.Description);
        Assert.Equal("Travel", existing.Category);
        Assert.Equal(new DateTime(2026, 6, 1), existing.EventDate);
        Assert.Equal(9, existing.DocumentId);
        Assert.Equal(UserId, existing.UserId);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_UnknownId_ReturnsNullAndDoesNotSave()
    {
        var result = await _service.UpdateAsync(
            42,
            UserId,
            new Event { Title = "New" });

        Assert.Null(result);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_BlankTitle_Throws()
    {
        _repository.Events.Add(new Event
        {
            Id = 1,
            UserId = UserId,
            Title = "Old"
        });

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.UpdateAsync(
                1,
                UserId,
                new Event { Title = " " }));

        Assert.Equal("Old", _repository.Events[0].Title);
    }

    [Fact]
    public async Task DeleteAsync_ExistingEvent_RemovesAndSaves()
    {
        _repository.Events.Add(new Event
        {
            Id = 1,
            UserId = UserId,
            Title = "Delete me"
        });

        var deleted = await _service.DeleteAsync(1, UserId);

        Assert.True(deleted);
        Assert.Empty(_repository.Events);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task DeleteAsync_ExistingEvent_AlsoRemovesItsReminders()
    {
        _repository.Events.Add(new Event
        {
            Id = 1,
            UserId = UserId,
            Title = "Delete me"
        });

        var reminders = new List<Reminder>
        {
            new() { Id = 10, UserId = UserId, EventId = 1 },
            new() { Id = 11, UserId = UserId, EventId = 1 }
        };

        _reminderRepositoryMock
            .Setup(r => r.GetByEventIdAsync(1))
            .ReturnsAsync(reminders);

        var deleted = await _service.DeleteAsync(1, UserId);

        Assert.True(deleted);
        Assert.Empty(_repository.Events);
        foreach (var reminder in reminders)
        {
            _reminderRepositoryMock.Verify(r => r.Delete(reminder), Times.Once);
        }
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task DeleteAsync_UnknownId_ReturnsFalseAndDoesNotSave()
    {
        var deleted = await _service.DeleteAsync(42, UserId);

        Assert.False(deleted);
        Assert.Equal(0, _repository.SaveCount);
    }

    private sealed class FakeEventRepository : IEventRepository
    {
        public List<Event> Events { get; } = [];
        public int SaveCount { get; private set; }

        public Task<Event?> GetByIdAsync(int id) =>
            Task.FromResult(Events.FirstOrDefault(e => e.Id == id));

        public Task<IEnumerable<Event>> GetAllAsync() =>
            Task.FromResult<IEnumerable<Event>>(Events.ToList());

        public Task<IEnumerable<Event>> GetByUserIdAsync(int userId) =>
            Task.FromResult<IEnumerable<Event>>(
                Events.Where(e => e.UserId == userId).ToList());

        public Task<Event?> GetByIdAndUserIdAsync(int id, int userId) =>
            Task.FromResult(
                Events.FirstOrDefault(e =>
                    e.Id == id && e.UserId == userId));

        public Task<IReadOnlyList<Event>> GetByDocumentIdAsync(int documentId, int userId) =>
            Task.FromResult<IReadOnlyList<Event>>(
                Events.Where(e => e.DocumentId == documentId && e.UserId == userId).ToList());

        public Task AddAsync(Event entity)
        {
            Events.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Event entity)
        {
        }

        public void Delete(Event entity) =>
            Events.Remove(entity);

        public Task SaveChangesAsync()
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task<IEnumerable<Event>> GetEventsBetweenAsync(
            int userId,
            DateTime start,
            DateTime end) =>
            Task.FromResult<IEnumerable<Event>>(
                Events
                    .Where(e =>
                        e.UserId == userId &&
                        e.EventDate >= start &&
                        e.EventDate <= end)
                    .OrderBy(e => e.EventDate)
                    .ToList());
    }
}