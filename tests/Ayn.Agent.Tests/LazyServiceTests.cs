using Ayn.Agent;
using Xunit;

namespace Ayn.Agent.Tests;

public sealed class LazyServiceTests
{
    [Fact]
    public void Nothing_is_created_until_first_requested()
    {
        int created = 0;
        var svc = new LazyService<object>(_ => { created++; return Task.FromResult<object>(new object()); });

        Assert.Equal(0, created);
        Assert.Equal(LazyServiceState.NotInitialized, svc.State);
    }

    [Fact]
    public async Task Concurrent_requests_share_one_initialization()
    {
        int created = 0;
        var svc = new LazyService<object>(async ct =>
        {
            Interlocked.Increment(ref created);
            await Task.Delay(100, ct);
            return new object();
        });

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => svc.GetAsync()));

        Assert.Equal(1, created);
        Assert.All(results, r => Assert.Same(results[0], r));
        Assert.Equal(LazyServiceState.Ready, svc.State);
    }

    [Fact]
    public async Task Later_requests_reuse_the_healthy_instance()
    {
        int created = 0;
        var svc = new LazyService<object>(_ => { created++; return Task.FromResult<object>(new object()); });

        var first = await svc.GetAsync();
        var second = await svc.GetAsync();

        Assert.Same(first, second);
        Assert.Equal(1, created);
    }

    [Fact]
    public async Task Failed_initialization_is_reported_and_can_be_retried()
    {
        int attempts = 0;
        var svc = new LazyService<object>(_ =>
        {
            attempts++;
            if (attempts == 1) throw new InvalidOperationException("dependency missing");
            return Task.FromResult<object>(new object());
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.GetAsync());
        Assert.Equal("dependency missing", ex.Message);
        Assert.Equal(LazyServiceState.Failed, svc.State);

        var recovered = await svc.GetAsync();
        Assert.NotNull(recovered);
        Assert.Equal(2, attempts);
        Assert.Equal(LazyServiceState.Ready, svc.State);
    }

    [Fact]
    public async Task A_cancelled_caller_does_not_cancel_the_shared_initialization()
    {
        int created = 0;
        var svc = new LazyService<object>(async ct =>
        {
            Interlocked.Increment(ref created);
            await Task.Delay(150);
            return new object();
        });

        using var cancelled = new CancellationTokenSource();
        var waiter = svc.GetAsync(cancelled.Token);
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter);

        var later = await svc.GetAsync();
        Assert.NotNull(later);
        Assert.Equal(1, created);
    }

    [Fact]
    public async Task Disposing_during_initialization_cancels_it_and_blocks_later_requests()
    {
        var observedCancel = new TaskCompletionSource<bool>();
        var svc = new LazyService<object>(async ct =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { observedCancel.TrySetResult(true); throw; }
            return new object();
        });

        var pending = svc.GetAsync();
        await svc.DisposeAsync();

        Assert.True(await observedCancel.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(LazyServiceState.Stopped, svc.State);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => svc.GetAsync());
    }

    [Fact]
    public async Task Disposing_a_ready_service_releases_the_instance_once()
    {
        int released = 0;
        var svc = new LazyService<object>(
            _ => Task.FromResult<object>(new object()),
            _ => { released++; return ValueTask.CompletedTask; });

        await svc.GetAsync();
        await svc.DisposeAsync();
        await svc.DisposeAsync();

        Assert.Equal(1, released);
        Assert.Equal(LazyServiceState.Stopped, svc.State);
    }

    [Fact]
    public async Task Disposing_a_service_that_never_started_is_safe()
    {
        var svc = new LazyService<object>(_ => Task.FromResult<object>(new object()));
        await svc.DisposeAsync();
        Assert.Equal(LazyServiceState.Stopped, svc.State);
    }
}
