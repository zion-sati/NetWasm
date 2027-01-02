// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class UnhandledFailureWatcherTests
{
    // .NET ends the process after the event, so the test has an event of its own.
    [Fact]
    public void TellsOfAFailureWhileItWatches()
    {
        UnhandledExceptionEventHandler? handlers = null;
        var failure = new InvalidOperationException("nobody handled it");
        List<Exception> told = [];

        using (new UnhandledFailureWatcher(handler => handlers += handler, handler => handlers -= handler).Watch(told.Add)) handlers!(this, new(failure, isTerminating: true));

        Assert.Null(handlers);
        Assert.Same(failure, Assert.Single(told));
    }

    [Fact]
    public void WatchesThisProcess()
    {
        using var watched = UnhandledFailureWatcher.OfThisProcess().Watch(static _ => { });

        Assert.NotNull(watched);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("add", () => new UnhandledFailureWatcher(null!, static _ => { }));
        Assert.Throws<ArgumentNullException>("remove", () => new UnhandledFailureWatcher(static _ => { }, null!));
        Assert.Throws<ArgumentNullException>("fails", () => UnhandledFailureWatcher.OfThisProcess().Watch(null!));
    }
}
