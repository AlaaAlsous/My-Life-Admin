namespace My_Life_Admin.Services;

public class PriceWatchBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<PriceWatchBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunAsync((service, token) => service.CheckDueAsync(token), stoppingToken);
            await RunAsync((service, token) => service.SendChangesAsync(token), stoppingToken);
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }

    private async Task RunAsync(Func<IPriceWatchService, CancellationToken, Task> action, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            await action(scope.ServiceProvider.GetRequiredService<IPriceWatchService>(), stoppingToken);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to process price watches");
        }
    }
}
