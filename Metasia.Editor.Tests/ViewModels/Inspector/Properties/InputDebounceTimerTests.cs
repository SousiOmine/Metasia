using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Metasia.Editor.ViewModels.Inspector.Properties;
using NUnit.Framework;

namespace Metasia.Editor.Tests.ViewModels.Inspector.Properties;

[TestFixture]
public class InputDebounceTimerTests
{
    [Test]
    public async Task Restart_AfterDelay_InvokesElapsedOnce()
    {
        int called = 0;
        using var timer = new InputDebounceTimer(TimeSpan.FromMilliseconds(30), () => called++, action => action());

        timer.Restart();
        await Task.Delay(250);

        Assert.That(called, Is.EqualTo(1));
    }

    [Test]
    public void RestartBeforeElapsed_PostponesAndInvokesOnce()
    {
        int called = 0;
        var queue = new Queue<Action>();
        using var timer = new InputDebounceTimer(TimeSpan.FromMilliseconds(50), () => called++, action => queue.Enqueue(action));

        timer.Restart();
        SpinWaitFor(() => queue.Count == 1);
        timer.Restart();
        queue.Dequeue()();
        Assert.That(called, Is.EqualTo(0));

        SpinWaitFor(() => queue.Count == 1);
        queue.Dequeue()();

        Assert.That(called, Is.EqualTo(1));
    }

    [Test]
    public void Cancel_PreventsElapsed()
    {
        int called = 0;
        var queue = new Queue<Action>();
        using var timer = new InputDebounceTimer(TimeSpan.FromMilliseconds(50), () => called++, action => queue.Enqueue(action));

        timer.Restart();
        SpinWaitFor(() => queue.Count == 1);
        timer.Cancel();
        queue.Dequeue()();

        Assert.That(called, Is.EqualTo(0));
    }

    [Test]
    public void DispatchQueuedBeforeRestart_IsDiscarded()
    {
        int called = 0;
        Action? queued = null;
        using var timer = new InputDebounceTimer(TimeSpan.FromMilliseconds(50), () => called++, action => queued = action);

        timer.Restart();
        SpinWaitFor(() => queued is not null);
        timer.Restart();

        queued!();

        Assert.That(called, Is.EqualTo(0));
    }

    [Test]
    public void DispatchQueuedBeforeDispose_IsDiscarded()
    {
        int called = 0;
        Action? queued = null;
        var timer = new InputDebounceTimer(TimeSpan.FromMilliseconds(50), () => called++, action => queued = action);

        timer.Restart();
        SpinWaitFor(() => queued is not null);
        timer.Dispose();

        queued!();

        Assert.That(called, Is.EqualTo(0));
        Assert.That(timer.IsDisposed, Is.True);
    }

    [Test]
    public void Dispose_AfterDisposeCallsTimerOperationsSafely()
    {
        int called = 0;
        var timer = new InputDebounceTimer(TimeSpan.FromMilliseconds(50), () => called++, action => action());

        timer.Dispose();
        timer.Restart();
        timer.Cancel();
        timer.Dispose();

        Assert.That(called, Is.EqualTo(0));
    }

    private static void SpinWaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("条件が時間内に満たされませんでした。");
            }
            System.Threading.Thread.Sleep(5);
        }
    }
}
