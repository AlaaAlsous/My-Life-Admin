using My_Life_Admin.Models;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public interface IDocumentEventSynchronizer
{
    // Stages event changes only; the caller saves them together with the document.
    Task SyncAsync(Document document);

    Task RemoveAsync(Document document);
}

public class DocumentEventSynchronizer(
    IEventRepository eventRepository,
    IReminderRepository reminderRepository) : IDocumentEventSynchronizer
{
    private const int MaxTitleLength = 200;
    private const string TitleSuffix = " expires";

    public async Task SyncAsync(Document document)
    {
        // A document that is not saved yet cannot have any events.
        var linked = document.Id == 0
            ? []
            : await eventRepository.GetByDocumentIdAsync(document.Id, document.UserId);

        // The first linked event is the one generated from the expiry date.
        var existing = linked.FirstOrDefault();

        if (document.ExpiryDate is not { } expiry)
        {
            if (existing is not null)
            {
                await DeleteRemindersAsync(existing);
                eventRepository.Delete(existing);
            }

            return;
        }

        if (existing is null)
        {
            await eventRepository.AddAsync(new Event
            {
                UserId = document.UserId,
                Document = document,
                Title = TitleFor(document),
                Category = document.Category ?? string.Empty,
                EventDate = EventDates.FromExpiry(expiry)
            });

            return;
        }

        var newDate = EventDates.FromExpiry(expiry);
        await MoveRemindersAsync(existing, newDate - existing.EventDate);

        existing.Title = TitleFor(document);
        existing.Category = document.Category ?? string.Empty;
        existing.EventDate = newDate;
        eventRepository.Update(existing);
    }

    public async Task RemoveAsync(Document document)
    {
        var linked = await eventRepository.GetByDocumentIdAsync(document.Id, document.UserId);

        foreach (var eventItem in linked)
        {
            await DeleteRemindersAsync(eventItem);
            eventRepository.Delete(eventItem);
        }
    }

    private async Task DeleteRemindersAsync(Event eventItem)
    {
        foreach (var reminder in await reminderRepository.GetByEventIdAsync(eventItem.Id))
        {
            reminderRepository.Delete(reminder);
        }
    }

    // A reminder keeps its distance to the expiry date. One that was already handled
    // is sent again for the new date, unless that time has passed too.
    private async Task MoveRemindersAsync(Event eventItem, TimeSpan change)
    {
        if (change == TimeSpan.Zero)
        {
            return;
        }

        foreach (var reminder in await reminderRepository.GetByEventIdAsync(eventItem.Id))
        {
            var newDate = reminder.ReminderDate + change;

            if (reminder.Status != ReminderStatus.Pending && newDate <= DateTime.UtcNow)
            {
                continue;
            }

            reminder.ReminderDate = newDate;
            reminder.Status = ReminderStatus.Pending;
            reminder.SentAt = null;
            reminder.FailedAttempts = 0;
            reminder.NextAttemptAt = null;
            reminderRepository.Update(reminder);
        }
    }

    internal static string TitleFor(Document document)
    {
        var name = string.IsNullOrWhiteSpace(document.Title) ? document.FileName : document.Title;
        return TextLimit.Cut(name, MaxTitleLength - TitleSuffix.Length) + TitleSuffix;
    }
}
