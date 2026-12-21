namespace ClassicMacIde.Core;

/// <summary>
/// Coalesces bursts of edits into one background job: each <see cref="Request"/> restarts the delay and cancels
/// the job still running for the previous request, so only the newest state is ever rendered.
/// </summary>
public sealed class RenderDebouncer : IDisposable
{
    private readonly TimeSpan _delay;
    private readonly Func<CancellationToken, Task> _work;
    private readonly Action<Exception>? _onError;
    private readonly object _gate = new();
    private CancellationTokenSource? _current;
    private bool _disposed;

    public RenderDebouncer(TimeSpan delay, Func<CancellationToken, Task> work, Action<Exception>? onError = null)
    {
        _delay = delay;
        _work = work;
        _onError = onError;
    }

    /// <summary>Schedules the job after the delay, replacing any pending or running one.</summary>
    public void Request()
    {
        CancellationTokenSource source;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _current?.Cancel();
            source = _current = new CancellationTokenSource();
        }

        _ = Task.Run(() => RunAsync(source));
    }

    /// <summary>Cancels the pending or running job without scheduling another.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            _current?.Cancel();
        }
    }

    private async Task RunAsync(CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(_delay, source.Token).ConfigureAwait(false);
            await _work(source.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (!source.IsCancellationRequested)
        {
            _onError?.Invoke(exception);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_current, source))
                {
                    _current = null;
                }
            }

            source.Dispose();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _current?.Cancel();
        }
    }
}
