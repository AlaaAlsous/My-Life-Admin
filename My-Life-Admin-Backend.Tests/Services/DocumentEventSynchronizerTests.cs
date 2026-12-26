using Moq;
using My_Life_Admin.Models;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;

namespace My_Life_Admin.Tests.Services;

public class DocumentEventSynchronizerTests
{
    private readonly Mock<IEventRepository> _eventRepositoryMock = new();
    private readonly Mock<IReminderRepository> _reminderRepositoryMock = new();
    private readonly DocumentEventSynchronizer _synchronizer;

    public DocumentEventSynchronizerTests()
    {
        _reminderRepositoryMock
            .Setup(r => r.GetByEventIdAsync(It.IsAny<int>()))
            .ReturnsAsync(new List<Reminder>());

        _synchronizer = new DocumentEventSynchronizer(
            _eventRepositoryMock.Object,
            _reminderRepositoryMock.Object);
    }

    private static Document Passport(int id = 5, DateTime? expiry = null) => new()
    {
        Id = id,
        UserId = 1,
        Title = "Passport",
        FileName = "passport.pdf",
        Category = "Identity",
        ExpiryDate = expiry
    };

    private void SetupLinked(params Event[] events)
    {
        _eventRepositoryMock
            .Setup(r => r.GetByDocumentIdAsync(5, 1))
            .ReturnsAsync(events);
    }

    [Fact]
    public async Task SyncAsync_CreatesEvent_WhenExpiryDateIsSetAndNoEventExists()
    {
        var document = Passport(expiry: new DateTime(2026, 12, 1));
        SetupLinked();

        await _synchronizer.SyncAsync(document);

        _eventRepositoryMock.Verify(
            r => r.AddAsync(It.Is<Event>(e =>
                e.UserId == 1 &&
                e.Document == document &&
                e.Title == "Passport expires" &&
                e.Category == "Identity" &&
                e.EventDate == new DateTime(2026, 12, 1, 12, 0, 0))),
            Times.Once);
    }

    [Fact]
    public async Task SyncAsync_CreatesEventForUnsavedDocument_WithoutLookingUpEvents()
    {
        var document = Passport(id: 0, expiry: new DateTime(2026, 12, 1));

        await _synchronizer.SyncAsync(document);

        _eventRepositoryMock.Verify(r => r.GetByDocumentIdAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        _eventRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Event>()), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_UsesFileName_WhenTitleIsEmpty()
    {
        var document = Passport(expiry: new DateTime(2026, 12, 1));
        document.Title = " ";
        SetupLinked();

        await _synchronizer.SyncAsync(document);

        _eventRepositoryMock.Verify(
            r => r.AddAsync(It.Is<Event>(e => e.Title == "passport.pdf expires")),
            Times.Once);
    }

    [Fact]
    public async Task SyncAsync_UpdatesExistingEvent_WhenExpiryDateChanges()
    {
        var existing = new Event { Id = 9, DocumentId = 5, Title = "Old", Category = "Old", EventDate = new DateTime(2026, 1, 1) };
        SetupLinked(existing);

        await _synchronizer.SyncAsync(Passport(expiry: new DateTime(2027, 3, 4)));

        Assert.Equal("Passport expires", existing.Title);
        Assert.Equal("Identity", existing.Category);
        Assert.Equal(new DateTime(2027, 3, 4, 12, 0, 0), existing.EventDate);
        _eventRepositoryMock.Verify(r => r.Update(existing), Times.Once);
        _eventRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Event>()), Times.Never);
    }

    [Fact]
    public async Task SyncAsync_DeletesEvent_WhenExpiryDateIsRemoved()
    {
        var existing = new Event { Id = 9, DocumentId = 5 };
        SetupLinked(existing);

        await _synchronizer.SyncAsync(Passport(expiry: null));

        _eventRepositoryMock.Verify(r => r.Delete(existing), Times.Once);
    }

    private Reminder SetupReminder(Event eventItem, int daysBefore, ReminderStatus status)
    {
        var reminder = new Reminder
        {
            Id = 3,
            EventId = eventItem.Id,
            ReminderDate = eventItem.EventDate.AddDays(-daysBefore),
            Status = status,
            SentAt = status == ReminderStatus.Sent ? DateTime.UtcNow : null,
            FailedAttempts = 2
        };
        _reminderRepositoryMock.Setup(r => r.GetByEventIdAsync(eventItem.Id)).ReturnsAsync([reminder]);
        SetupLinked(eventItem);
        return reminder;
    }

    [Theory]
    [InlineData(ReminderStatus.Pending)]
    [InlineData(ReminderStatus.Sent)]
    [InlineData(ReminderStatus.Failed)]
    public async Task SyncAsync_ExpiryDateMovedForward_MovesTheReminderToo(ReminderStatus status)
    {
        var oldDate = DateTime.UtcNow.Date.AddDays(3).AddHours(12);
        var reminder = SetupReminder(new Event { Id = 9, DocumentId = 5, EventDate = oldDate }, 7, status);

        await _synchronizer.SyncAsync(Passport(expiry: oldDate.AddYears(1)));

        Assert.Equal(oldDate.AddYears(1).AddDays(-7), reminder.ReminderDate);
        Assert.Equal(ReminderStatus.Pending, reminder.Status);
        Assert.Null(reminder.SentAt);
        Assert.Equal(0, reminder.FailedAttempts);
    }

    [Fact]
    public async Task SyncAsync_SentReminderWouldStillBeInThePast_IsNotSentAgain()
    {
        var oldDate = DateTime.UtcNow.Date.AddDays(3).AddHours(12);
        var reminder = SetupReminder(new Event { Id = 9, DocumentId = 5, EventDate = oldDate }, 7, ReminderStatus.Sent);

        await _synchronizer.SyncAsync(Passport(expiry: oldDate.AddDays(1)));

        Assert.Equal(ReminderStatus.Sent, reminder.Status);
        Assert.Equal(oldDate.AddDays(-7), reminder.ReminderDate);
    }

    [Fact]
    public async Task SyncAsync_SameExpiryDate_LeavesTheReminderAlone()
    {
        var date = DateTime.UtcNow.Date.AddDays(30).AddHours(12);
        var reminder = SetupReminder(new Event { Id = 9, DocumentId = 5, EventDate = date }, 7, ReminderStatus.Sent);

        await _synchronizer.SyncAsync(Passport(expiry: date));

        Assert.Equal(ReminderStatus.Sent, reminder.Status);
    }

    [Fact]
    public async Task SyncAsync_ExpiryDateRemoved_DeletesTheReminder()
    {
        var eventItem = new Event { Id = 9, DocumentId = 5, EventDate = DateTime.UtcNow.AddDays(30) };
        var reminder = SetupReminder(eventItem, 7, ReminderStatus.Pending);

        await _synchronizer.SyncAsync(Passport(expiry: null));

        _reminderRepositoryMock.Verify(r => r.Delete(reminder), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_DoesNothing_WhenNoExpiryDateAndNoEvent()
    {
        SetupLinked();

        await _synchronizer.SyncAsync(Passport(expiry: null));

        _eventRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Event>()), Times.Never);
        _eventRepositoryMock.Verify(r => r.Delete(It.IsAny<Event>()), Times.Never);
    }

    [Fact]
    public async Task SyncAsync_OnlyTouchesTheFirstLinkedEvent()
    {
        var generated = new Event { Id = 9, DocumentId = 5 };
        var manual = new Event { Id = 10, DocumentId = 5, Title = "Manual" };
        SetupLinked(generated, manual);

        await _synchronizer.SyncAsync(Passport(expiry: null));

        _eventRepositoryMock.Verify(r => r.Delete(generated), Times.Once);
        _eventRepositoryMock.Verify(r => r.Delete(manual), Times.Never);
    }

    [Fact]
    public async Task RemoveAsync_DeletesAllLinkedEvents()
    {
        var first = new Event { Id = 9, DocumentId = 5 };
        var second = new Event { Id = 10, DocumentId = 5 };
        SetupLinked(first, second);

        await _synchronizer.RemoveAsync(Passport());

        _eventRepositoryMock.Verify(r => r.Delete(first), Times.Once);
        _eventRepositoryMock.Verify(r => r.Delete(second), Times.Once);
    }
}
