namespace My_Life_Admin.Ai;

public interface IAiQuota
{
    // Counts one request to the AI service, or throws AiLimitException when a daily limit is reached.
    Task TakeAsync(int userId, CancellationToken cancellationToken = default);
}
