using ClassicMacIde.Core;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class RenderDebouncerTests
{
    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task BurstOfRequestsRunsTheJobOnce()
    {
        var runs = 0;
        using var debouncer = new RenderDebouncer(TimeSpan.FromMilliseconds(400), _ =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });
        for (var i = 0; i < 5; i++)
        {
            debouncer.Request();
            await Task.Delay(5);
        }

        await WaitUntil(() => runs >= 1);
        await Task.Delay(300);
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task NewerRequestCancelsTheRunningJob()
    {
        var started = new TaskCompletionSource();
        var cancelled = new TaskCompletionSource<bool>();
        var calls = 0;
        using var debouncer = new RenderDebouncer(TimeSpan.FromMilliseconds(10), async token =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                started.SetResult();
                try
                {
                    await Task.Delay(5000, token);
                    cancelled.SetResult(false);
                }
                catch (OperationCanceledException)
                {
                    cancelled.SetResult(true);
                    throw;
                }
            }
        });
        debouncer.Request();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        debouncer.Request();
        Assert.True(await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await WaitUntil(() => calls >= 2);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task FailureIsReportedAndDoesNotKillLaterRequests()
    {
        var errors = 0;
        var runs = 0;
        using var debouncer = new RenderDebouncer(
            TimeSpan.FromMilliseconds(5),
            _ => Interlocked.Increment(ref runs) == 1 ? throw new InvalidOperationException("x") : Task.CompletedTask,
            _ => Interlocked.Increment(ref errors));
        debouncer.Request();
        await WaitUntil(() => errors >= 1);
        debouncer.Request();
        await WaitUntil(() => runs >= 2);
        Assert.Equal(1, errors);
        Assert.Equal(2, runs);
    }
}
