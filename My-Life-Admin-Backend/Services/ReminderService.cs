using My_Life_Admin.Models;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public class ReminderService(
    IReminderRepository repository,
    IEventRepository eventRepository,
    IDocumentRepository documentRepository) : IReminderService
{
    public const string EventNotFoundError = "The event was not found.";
    public const string DocumentNotFoundError = "The document was not found.";

    public static readonly IReadOnlyList<TimeSpan> RetryDelays =
    [
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(30),
        TimeSpan.FromHours(2),
        TimeSpan.FromHours(6),
        TimeSpan.FromHours(24)
    ];

    public Task<IEnumerable<Reminder>> GetPendingAsync(int userId)
    {
        return repository.GetPendingAsync(userId);
    }

    public async Task<Reminder?> MarkAsSentAsync(int id, int userId)
    {
        var reminder = await repository.GetByIdAndUserIdAsync(id, userId);

        if (reminder is null)
        {
            return null;
        }

        reminder.Status = ReminderStatus.Sent;
        reminder.SentAt = DateTime.UtcNow;
        reminder.NextAttemptAt = null;

        repository.Update(reminder);
        await repository.SaveChangesAsync();

        return reminder;
    }

    public async Task<Reminder?> MarkAsSkippedAsync(int id, int userId)
    {
        var reminder = await repository.GetByIdAndUserIdAsync(id, userId);

        if (reminder is null)
        {
            return null;
        }

        reminder.Status = ReminderStatus.Skipped;
        reminder.SentAt = null;
        reminder.NextAttemptAt = null;

        repository.Update(reminder);
        await repository.SaveChangesAsync();

        return reminder;
    }

    public async Task<Reminder?> MarkAsFailedAsync(int id, int userId)
    {
        var reminder = await repository.GetByIdAndUserIdAsync(id, userId);

        if (reminder is null)
        {
            return null;
        }

        var canRetry = reminder.FailedAttempts < RetryDelays.Count;

        reminder.Status = canRetry ? ReminderStatus.Pending : ReminderStatus.Failed;
        reminder.SentAt = null;
        reminder.NextAttemptAt = canRetry
            ? DateTime.UtcNow + RetryDelays[reminder.FailedAttempts]
            : null;
        reminder.FailedAttempts++;

        repository.Update(reminder);
        await repository.SaveChangesAsync();

        return reminder;
    }

    public Task<IEnumerable<Reminder>> GetAllAsync(int userId)
    {
        return repository.GetByUserIdAsync(userId);
    }

    public Task<Reminder?> GetByIdAsync(int id, int userId)
    {
        return repository.GetByIdAndUserIdAsync(id, userId);
    }

    public async Task<Reminder> AddAsync(Reminder reminder)
    {
        await ValidateLinksAsync(reminder, reminder.UserId);

        reminder.Status = ReminderStatus.Pending;
        reminder.SentAt = null;

        await repository.AddAsync(reminder);
        await repository.SaveChangesAsync();

        return reminder;
    }

    public async Task<Reminder?> UpdateAsync(
        int id,
        int userId,
        Reminder changes)
    {
        var existing = await repository.GetByIdAndUserIdAsync(id, userId);

        if (existing is null)
        {
            return null;
        }

        await ValidateLinksAsync(changes, userId);

        if (existing.ReminderDate != changes.ReminderDate)
        {
            existing.Status = ReminderStatus.Pending;
            existing.SentAt = null;
            existing.FailedAttempts = 0;
            existing.NextAttemptAt = null;
        }

        existing.EventId = changes.EventId;
        existing.DocumentId = changes.DocumentId;
        existing.ReminderDate = changes.ReminderDate;

        repository.Update(existing);
        await repository.SaveChangesAsync();

        return existing;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        var reminder = await repository.GetByIdAndUserIdAsync(id, userId);

        if (reminder is null)
        {
            return false;
        }

        repository.Delete(reminder);
        await repository.SaveChangesAsync();

        return true;
    }

    public Task<IEnumerable<Reminder>> GetAllPendingAsync()
    {
        return repository.GetAllPendingAsync();
    }

    private async Task ValidateLinksAsync(Reminder reminder, int userId)
    {
        if (reminder.EventId is { } eventId &&
            await eventRepository.GetByIdAndUserIdAsync(eventId, userId) is null)
        {
            throw new ArgumentException(EventNotFoundError);
        }

        if (reminder.DocumentId is { } documentId &&
            await documentRepository.GetByIdForUserAsync(documentId, userId) is null)
        {
            throw new ArgumentException(DocumentNotFoundError);
        }
    }
}