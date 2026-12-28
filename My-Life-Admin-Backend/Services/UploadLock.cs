namespace My_Life_Admin.Services;

// Lets one upload per user finish at a time, so that simultaneous uploads cannot pass the storage limit together.
public sealed class UploadLock
{
    private readonly SemaphoreSlim[] _locks =
        Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task<IDisposable> AcquireAsync(int userId)
    {
        var semaphore = _locks[(uint)userId % _locks.Length];
        await semaphore.WaitAsync();
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }
}
