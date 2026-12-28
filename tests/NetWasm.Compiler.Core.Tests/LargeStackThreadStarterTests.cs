// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class LargeStackThreadStarterTests
{
    [Fact]
    public async Task TheWorkRunsOnABackgroundThreadOfItsOwn()
    {
        var ran = new TaskCompletionSource<(bool IsBackground, bool IsThreadPoolThread)>(TaskCreationOptions.RunContinuationsAsynchronously);

        new LargeStackThreadStarter().Start(() => ran.SetResult(
            (Thread.CurrentThread.IsBackground, Thread.CurrentThread.IsThreadPoolThread)));

        var thread = await ran.Task.WaitAsync(TimeSpan.FromMinutes(10), TestContext.Current.CancellationToken);
        Assert.True(thread.IsBackground);
        Assert.False(thread.IsThreadPoolThread);
    }
}
