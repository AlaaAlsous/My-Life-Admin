using My_Life_Admin.Models;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public class EventService(
    IEventRepository repository,
    IReminderRepository reminderRepository,
    IDocumentRepository documentRepository) : IEventService
{
    public const string TitleRequiredError = "Title is required.";
    public const string DocumentNotFoundError = "The document was not found.";

    public Task<Event?> GetByIdAsync(int id, int userId)
    {
        return repository.GetByIdAndUserIdAsync(id, userId);
    }

    public Task<IEnumerable<Event>> GetAllAsync(int userId)
    {
        return repository.GetByUserIdAsync(userId);
    }

    public async Task<IEnumerable<Event>> GetBetweenAsync(
        int userId,
        DateTime start,
        DateTime end)
    {
        if (end < start)
        {
            throw new ArgumentException(
                "End must not be before start.",
                nameof(end));
        }

        return await repository.GetEventsBetweenAsync(
            userId,
            start,
            end);
    }

    public async Task<IEnumerable<Event>> GetForMonthAsync(
        int userId,
        int year,
        int month)
    {
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1).AddTicks(-1);

        return await GetBetweenAsync(userId, start, end);
    }

    public async Task<Event> CreateAsync(Event newEvent)
    {
        ValidateTitle(newEvent);
        await ValidateDocumentAsync(newEvent.DocumentId, newEvent.UserId);

        await repository.AddAsync(newEvent);
        await repository.SaveChangesAsync();

        return newEvent;
    }

    public async Task<Event?> UpdateAsync(
        int id,
        int userId,
        Event changes)
    {
        ValidateTitle(changes);

        var existing = await repository.GetByIdAndUserIdAsync(
            id,
            userId);

        if (existing is null)
        {
            return null;
        }

        await ValidateDocumentAsync(changes.DocumentId, userId);

        existing.Title = changes.Title;
        existing.Description = changes.Description;
        existing.Category = changes.Category;
        existing.EventDate = changes.EventDate;
        existing.DocumentId = changes.DocumentId;

        repository.Update(existing);
        await repository.SaveChangesAsync();

        return existing;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        var existing = await repository.GetByIdAndUserIdAsync(
            id,
            userId);

        if (existing is null)
        {
            return false;
        }

        // Cascade: delete reminders that belong to this event.
        var reminders = await reminderRepository.GetByEventIdAsync(id);

        foreach (var reminder in reminders)
        {
            reminderRepository.Delete(reminder);
        }

        repository.Delete(existing);
        await repository.SaveChangesAsync();

        return true;
    }

    private static void ValidateTitle(Event e)
    {
        if (string.IsNullOrWhiteSpace(e.Title))
        {
            throw new ArgumentException(TitleRequiredError);
        }
    }

    private async Task ValidateDocumentAsync(int? documentId, int userId)
    {
        if (documentId is { } id && await documentRepository.GetByIdForUserAsync(id, userId) is null)
        {
            throw new ArgumentException(DocumentNotFoundError);
        }
    }
}