using Microsoft.Extensions.Options;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Prices;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public class PriceWatchService(
    IPriceWatchRepository repository,
    IPriceReader priceReader,
    IEmailService emailService,
    IOptions<PriceWatchOptions> options,
    TimeProvider timeProvider,
    ILogger<PriceWatchService> logger) : IPriceWatchService
{
    public const string InvalidLinkError = "Paste the full link to a product, for example https://shop.com/product.";
    public const string TooLongLinkError = "The link is too long. Remove the part after the question mark and try again.";
    public const string OtherProductError = "The link now leads to another product. Remove it and add the right link.";
    public const string AlreadyWatchedError = "You already watch this product.";
    public const string OtherCurrencyError = "The shop shows the price in another currency right now.";

    private static readonly SemaphoreSlim AddLock = new(1, 1);
    private static readonly TimeSpan EmailRetry = TimeSpan.FromHours(1);

    private readonly PriceWatchOptions _options = options.Value;

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public Task<List<PriceWatch>> GetByUserIdAsync(int userId) => repository.GetByUserIdAsync(userId);

    public async Task<PriceWatch> AddAsync(int userId, string? link, CancellationToken cancellationToken)
    {
        var url = ToUrl(link) ?? throw new ArgumentException(InvalidLinkError);
        if (url.Length > PriceWatch.MaxUrlLength)
        {
            throw new ArgumentException(TooLongLinkError);
        }

        await EnsureCanAddAsync(userId, url);

        var reading = await priceReader.ReadAsync(url, cancellationToken);

        var now = Now;
        var watch = new PriceWatch
        {
            UserId = userId,
            Url = url,
            Title = reading.Title,
            Price = reading.Price,
            Currency = reading.Currency,
            NotifiedPrice = reading.Price,
            CreatedAt = now,
            CheckedAt = now,
            NextCheckAt = now + _options.CheckInterval
        };

        // Reading the page takes a while, so the same link may have been added meanwhile.
        await AddLock.WaitAsync(cancellationToken);
        try
        {
            await EnsureCanAddAsync(userId, url);
            await repository.AddAsync(watch);
        }
        finally
        {
            AddLock.Release();
        }

        return watch;
    }

    public async Task<PriceWatch?> CheckAsync(int id, int userId, CancellationToken cancellationToken)
    {
        if (await repository.GetByIdAndUserIdAsync(id, userId) is not { } watch)
        {
            return null;
        }

        await ReadAgainAsync(watch, cancellationToken);

        return await repository.GetByIdAndUserIdAsync(id, userId);
    }

    public Task DeleteAsync(int id, int userId) => repository.DeleteAsync(id, userId);

    public async Task CheckDueAsync(CancellationToken cancellationToken)
    {
        foreach (var watch in await repository.GetToCheckAsync(Now))
        {
            try
            {
                await ReadAgainAsync(watch, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not check price watch {PriceWatchId}", watch.Id);
                await repository.SaveErrorAsync(watch.Id, ProductPageReader.UnreachableError, Now + _options.CheckInterval);
            }
        }
    }

    public async Task SendChangesAsync(CancellationToken cancellationToken)
    {
        foreach (var watch in await repository.GetToNotifyAsync(Now))
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Saved before the email is sent, so that a fault afterwards does not send it again every minute.
            if (!await repository.TryStartNotifyingAsync(watch.Id, Now, Now + EmailRetry))
            {
                continue;
            }

            try
            {
                if (watch.User.Settings is not { EmailNotifications: false })
                {
                    await emailService.SendPriceChangeAsync(watch.User.Email, watch);
                }

                await repository.MarkAsNotifiedAsync(watch.Id, watch.Price, Now);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not send the new price of price watch {PriceWatchId}", watch.Id);
            }
        }
    }

    private async Task ReadAgainAsync(PriceWatch watch, CancellationToken cancellationToken)
    {
        try
        {
            var reading = await priceReader.ReadAsync(watch.Url, cancellationToken);

            // Another currency is another number for the same price, not a change.
            if (watch.Currency is not null && reading.Currency is not null && reading.Currency != watch.Currency)
            {
                throw new PriceReadException(OtherCurrencyError);
            }

            // Shops often send the link of a removed product to a similar one.
            if (reading.IsRedirected && reading.Title != watch.Title)
            {
                throw new PriceReadException(OtherProductError);
            }

            await repository.SaveReadingAsync(watch.Id, reading, Now, Now + _options.CheckInterval);
        }
        catch (PriceReadException ex)
        {
            await repository.SaveErrorAsync(watch.Id, ex.Message, Now + _options.CheckInterval);
        }
    }

    private async Task EnsureCanAddAsync(int userId, string url)
    {
        var watches = await repository.GetByUserIdAsync(userId);

        if (watches.Any(w => w.Url == url))
        {
            throw new ArgumentException(AlreadyWatchedError);
        }

        if (watches.Count >= _options.MaxPerUser)
        {
            throw new ArgumentException($"You can watch up to {_options.MaxPerUser} products. Remove one first.");
        }
    }

    private static string? ToUrl(string? link)
    {
        var text = link?.Trim() ?? string.Empty;
        if (!text.Contains("://"))
        {
            text = $"https://{text}";
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            uri.UserInfo.Length > 0 ||
            !(uri.Host.Contains('.') || uri.IsLoopback))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Query);
    }
}
