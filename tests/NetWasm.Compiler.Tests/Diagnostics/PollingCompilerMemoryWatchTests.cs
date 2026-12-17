// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.Compiler.Tests.Diagnostics;

public sealed class PollingCompilerMemoryWatchTests
{
    [Fact]
    public void EachTickReleasesMemoryUntilTheWatchIsDisposed()
    {
        var releaser = new CountingReleaser();
        var time = new ManualTimeProvider();
        var watch = new PollingCompilerMemoryWatch(releaser, time).Watch();
        var timer = Assert.Single(time.Timers);
        Assert.Equal(PollingCompilerMemoryWatch.Interval, timer.DueTime);
        Assert.Equal(PollingCompilerMemoryWatch.Interval, timer.Period);

        timer.Fire();
        watch.Dispose();
        // A tick already on its way when the watch was disposed: a timer's Dispose does not wait for it.
        timer.Fire();

        Assert.Equal(1, releaser.Releases);
        Assert.True(timer.Disposed);
    }

    [Fact]
    public async Task DisposeWaitsForATickUnderWay()
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var entered = new ManualResetEventSlim();
        using var proceed = new ManualResetEventSlim();
        var releaser = new CountingReleaser(entered, proceed);
        var time = new ManualTimeProvider();
        var watch = new PollingCompilerMemoryWatch(releaser, time).Watch();
        var tick = Task.Run(Assert.Single(time.Timers).Fire, cancellation);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(30), cancellation));

        var disposing = Task.Run(watch.Dispose, cancellation);

        await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation);
        Assert.False(disposing.IsCompleted);
        proceed.Set();
        await disposing.WaitAsync(TimeSpan.FromSeconds(30), cancellation);
        await tick;
        Assert.Equal(1, releaser.Releases);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PollingCompilerMemoryWatch(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(() => new PollingCompilerMemoryWatch(new CountingReleaser(), null!));
    }

    private sealed class CountingReleaser(
        ManualResetEventSlim? entered = null, ManualResetEventSlim? proceed = null) : ICompilerMemoryReleaser
    {
        private int _releases;

        public int Releases => Volatile.Read(ref _releases);

        public void Release()
        {
            entered?.Set();
            proceed?.Wait();
            Interlocked.Increment(ref _releases);
        }
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        public List<ManualTimer> Timers { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, dueTime, period);
            Timers.Add(timer);
            return timer;
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) : ITimer
    {
        public TimeSpan DueTime { get; } = dueTime;

        public TimeSpan Period { get; } = period;

        public bool Disposed { get; private set; }

        public void Fire() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return default;
        }
    }
}
