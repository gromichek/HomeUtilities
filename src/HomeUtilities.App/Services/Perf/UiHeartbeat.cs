#if WINDOWS
using System.Diagnostics;
using Microsoft.UI.Dispatching;

namespace HomeUtilities.App.Services.Perf;

/// <summary>Posts to the UI thread again and again from its own thread and keeps the longest time it took to be answered.</summary>
public sealed class UiHeartbeat : IDisposable
{
    private readonly DispatcherQueue _queue;
    private readonly object _lock = new();
    private readonly AutoResetEvent _answered = new(false);
    private long _pendingSince;
    private long _lastBlock = Stopwatch.GetTimestamp();
    private double _longest;
    private volatile bool _stopped;

    public UiHeartbeat(DispatcherQueue queue)
    {
        _queue = queue;
        new Thread(Run) { IsBackground = true, Name = "UI heartbeat" }.Start();
    }

    /// <summary>Time since the UI thread was last found blocked for a noticeable time.</summary>
    public TimeSpan SinceBlock
    {
        get
        {
            lock (_lock)
            {
                return Stopwatch.GetElapsedTime(_lastBlock);
            }
        }
    }

    /// <summary>The longest wait since the last <see cref="Reset"/>, in milliseconds.</summary>
    public double LongestMs
    {
        get
        {
            lock (_lock)
            {
                var pending = _pendingSince == 0 ? 0 : Stopwatch.GetElapsedTime(_pendingSince).TotalMilliseconds;
                return Math.Max(_longest, pending);
            }
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _longest = 0;
        }
    }

    public void Dispose() => _stopped = true;

    private void Run()
    {
        while (!_stopped)
        {
            var posted = Stopwatch.GetTimestamp();
            lock (_lock)
            {
                _pendingSince = posted;
            }

            if (!_queue.TryEnqueue(() => Answer(posted)))
            {
                return;
            }

            while (!_answered.WaitOne(200) && !_stopped)
            {
            }

            Thread.Sleep(5);
        }
    }

    private void Answer(long posted)
    {
        var waited = Stopwatch.GetElapsedTime(posted).TotalMilliseconds;
        lock (_lock)
        {
            _pendingSince = 0;
            _longest = Math.Max(_longest, waited);
            if (waited > 50)
            {
                _lastBlock = Stopwatch.GetTimestamp();
            }
        }

        _answered.Set();
    }
}
#endif
