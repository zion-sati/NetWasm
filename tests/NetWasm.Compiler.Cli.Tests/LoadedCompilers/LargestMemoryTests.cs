// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LargestMemoryTests
{
    // Whatever other tests do meanwhile, the most never falls.
    [Fact]
    public void WhatWasNeededOnceStays()
    {
        var before = LargestMemory.OfThisProcess();
        var most = Touch(64 << 20);

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

        Assert.InRange(before, 1, most);
        // Linux counts what each processor has not reported yet only roughly, and macOS has no number for the most.
        Assert.InRange(LargestMemory.OfThisProcess(), OperatingSystem.IsMacOS() ? 1 : most - (32 << 20), long.MaxValue);
    }

    // All of it used.
    private static long Touch(int size)
    {
        var bytes = new byte[size];
        Array.Fill(bytes, (byte)1);
        var most = LargestMemory.OfThisProcess();
        GC.KeepAlive(bytes);
        return most;
    }
}
