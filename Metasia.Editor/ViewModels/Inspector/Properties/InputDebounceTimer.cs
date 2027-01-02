using System;
using Avalonia;
using Avalonia.Threading;

namespace Metasia.Editor.ViewModels.Inspector.Properties;

/// <summary>
/// 入力の確定を遅らせるタイマー。最後の再起動から指定時間たつとコールバックを1回呼ぶ。
/// 再起動のたびにタイマーを作り直し、再起動前や破棄前に予約された発火は世代番号の不一致で捨てる。
/// </summary>
internal sealed class InputDebounceTimer : IDisposable
{
    private readonly TimeSpan _delay;
    private readonly Action _elapsed;
    private readonly Action<Action> _dispatch;
    private readonly object _lock = new();
    private System.Timers.Timer? _timer;
    private int _generation;
    private bool _isDisposed;

    public InputDebounceTimer(TimeSpan delay, Action elapsed, Action<Action>? dispatch = null)
    {
        ArgumentNullException.ThrowIfNull(elapsed);
        _delay = delay;
        _elapsed = elapsed;
        _dispatch = dispatch ?? DispatchToUiThread;
    }

    public bool IsDisposed
    {
        get
        {
            lock (_lock)
            {
                return _isDisposed;
            }
        }
    }

    public void Restart()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            int generation = ++_generation;
            var next = new System.Timers.Timer(_delay.TotalMilliseconds) { AutoReset = false };
            next.Elapsed += (_, _) => OnTimerElapsed(generation);
            DisposeCurrentTimer();
            _timer = next;
            next.Start();
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _generation++;
            DisposeCurrentTimer();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _generation++;
            DisposeCurrentTimer();
        }
    }

    private void DisposeCurrentTimer()
    {
        if (_timer is null)
        {
            return;
        }

        _timer.Stop();
        _timer.Dispose();
        _timer = null;
    }

    private void OnTimerElapsed(int generation)
    {
        _dispatch(() =>
        {
            lock (_lock)
            {
                if (_isDisposed || generation != _generation)
                {
                    return;
                }
            }

            _elapsed();
        });
    }

    private static void DispatchToUiThread(Action action)
    {
        if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.Post(action);
    }
}
