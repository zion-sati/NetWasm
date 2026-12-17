// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.GarbageCollection;
using Xunit;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class InstructionOffsetSetTests
{
    // The set holds exactly the offsets added, across word boundaries and well past the first word.
    [Fact]
    public void HoldsExactlyTheOffsetsAdded()
    {
        int[] added = [0, 1, 5, 63, 64, 65, 127, 128, 1000, 4097];
        var builder = new InstructionOffsetSet.Builder();
        foreach (var offset in added.Reverse()) builder.Add(offset);
        var set = builder.ToSet();

        for (var offset = -70; offset < 4200; offset++)
        {
            Assert.Equal(added.Contains(offset), set.Contains(offset));
        }
        Assert.False(set.Contains(int.MinValue));
        Assert.False(set.Contains(int.MaxValue));
    }

    // A built set does not change when its builder goes on adding.
    [Fact]
    public void BuiltSetIsIndependentOfItsBuilder()
    {
        var builder = new InstructionOffsetSet.Builder();
        builder.Add(3);
        var set = builder.ToSet();
        builder.Add(4);
        builder.Add(300);

        Assert.True(set.Contains(3));
        Assert.False(set.Contains(4));
        Assert.False(set.Contains(300));
    }

    [Fact]
    public void EmptyHoldsNothing()
    {
        Assert.Same(InstructionOffsetSet.Empty, new InstructionOffsetSet.Builder().ToSet());
        Assert.False(InstructionOffsetSet.Empty.Contains(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InstructionOffsetSet.Builder().Add(-1));
    }
}
