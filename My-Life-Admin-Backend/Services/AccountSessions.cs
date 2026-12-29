namespace My_Life_Admin.Services;

// Knows the running requests of every account, so that they can be ended before the account is removed.
public sealed class AccountSessions
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(30);

    private readonly Dictionary<HttpContext, int> _running = [];
    private readonly SemaphoreSlim _closeLock = new(1, 1);
    private int? _closedUserId;
    private TaskCompletionSource _allEnded = new();

    // Must be called before the account is checked, so that a removal either sees the request or is seen by the check.
    public bool TryStart(HttpContext context, int userId)
    {
        lock (_running)
        {
            if (userId == _closedUserId || !_running.TryAdd(context, userId))
            {
                return false;
            }
        }

        context.Response.RegisterForDispose(new Registration(this, context));
        return true;
    }

    // Ends all requests of the account, and lets no new ones in while the action runs.
    public async Task RunClosedAsync(int userId, Func<Task> action)
    {
        await _closeLock.WaitAsync();
        try
        {
            lock (_running)
            {
                _closedUserId = userId;
                _allEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                var contexts = _running.Where(r => r.Value == userId).Select(r => r.Key).ToList();
                if (contexts.Count == 0)
                {
                    _allEnded.SetResult();
                }

                // Inside the lock, because an ended request may give its connection to somebody else.
                foreach (var context in contexts)
                {
                    context.Abort();
                }
            }

            await _allEnded.Task.WaitAsync(MaxWait);
            await action();
        }
        finally
        {
            lock (_running)
            {
                _closedUserId = null;
            }

            _closeLock.Release();
        }
    }

    private void End(HttpContext context)
    {
        lock (_running)
        {
            if (_running.Remove(context, out var userId) && userId == _closedUserId && !_running.ContainsValue(userId))
            {
                _allEnded.TrySetResult();
            }
        }
    }

    private sealed class Registration(AccountSessions sessions, HttpContext context) : IDisposable
    {
        public void Dispose() => sessions.End(context);
    }
}
