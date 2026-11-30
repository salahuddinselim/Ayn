namespace Ayn.Agent;

public enum LazyServiceState
{
    NotInitialized,
    Initializing,
    Ready,
    Failed,
    Stopped
}

/// <summary>
/// Creates a service on first request and shares that one initialization between callers.
/// <list type="bullet">
/// <item>Concurrent callers share a single factory invocation.</item>
/// <item>A failed initialization is reported to its callers and the next request retries it.</item>
/// <item>A caller's cancellation cancels only that caller's wait, never the shared initialization.</item>
/// <item>Disposing cancels an in-flight initialization, releases a created instance once, and blocks later requests.</item>
/// </list>
/// </summary>
public sealed class LazyService<T> : IAsyncDisposable where T : class
{
    private readonly Func<CancellationToken, Task<T>> _factory;
    private readonly Func<T, ValueTask>? _release;
    private readonly object _gate = new();
    private Task<T>? _init;
    private CancellationTokenSource? _cts;
    private T? _value;
    private LazyServiceState _state = LazyServiceState.NotInitialized;
    private bool _disposed;

    public LazyService(Func<CancellationToken, Task<T>> factory, Func<T, ValueTask>? release = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _release = release;
    }

    public LazyServiceState State
    {
        get { lock (_gate) return _state; }
    }

    public Task<T> GetAsync(CancellationToken ct = default)
    {
        Task<T> init;
        lock (_gate)
        {
            if (_disposed)
                return Task.FromException<T>(new ObjectDisposedException(nameof(LazyService<T>)));

            if (_value is not null && _state == LazyServiceState.Ready)
                return Task.FromResult(_value);

            if (_init is null || _state == LazyServiceState.Failed)
            {
                _cts?.Dispose();
                _cts = new CancellationTokenSource();
                _state = LazyServiceState.Initializing;
                _init = RunInitAsync(_cts.Token);
            }
            init = _init;
        }
        // The waiter's token cancels only this wait; the shared initialization keeps running.
        return init.WaitAsync(ct);
    }

    private async Task<T> RunInitAsync(CancellationToken token)
    {
        try
        {
            var created = await _factory(token).ConfigureAwait(false);
            bool releaseNow;
            lock (_gate)
            {
                releaseNow = _disposed;
                if (!releaseNow)
                {
                    _value = created;
                    _state = LazyServiceState.Ready;
                }
            }
            if (releaseNow)
            {
                await ReleaseAsync(created).ConfigureAwait(false);
                throw new OperationCanceledException("The service was stopped during initialization.");
            }
            return created;
        }
        catch
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    _state = LazyServiceState.Stopped;
                }
                else
                {
                    _state = LazyServiceState.Failed;   // the next request starts a new attempt
                }
            }
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Task<T>? init;
        T? value;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _cts?.Cancel();
            init = _init;
            value = _value;
            _value = null;
            if (value is null) _state = LazyServiceState.Stopped;
        }

        if (init is not null)
        {
            try { await init.ConfigureAwait(false); }
            catch { /* the initialization was cancelled or failed; nothing to release */ }
        }

        if (value is not null)
        {
            await ReleaseAsync(value).ConfigureAwait(false);
            lock (_gate) _state = LazyServiceState.Stopped;
        }
        lock (_gate)
        {
            _cts?.Dispose();
            _cts = null;
        }
    }

    private async ValueTask ReleaseAsync(T instance)
    {
        if (_release is not null)
            await _release(instance).ConfigureAwait(false);
        else if (instance is IDisposable disposable)
            disposable.Dispose();
    }
}
