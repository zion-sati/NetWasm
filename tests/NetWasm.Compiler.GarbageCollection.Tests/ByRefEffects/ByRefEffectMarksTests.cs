// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ByRefEffectMarksTests
{
    [Fact]
    public void NothingMarkedIsNoEffects()
    {
        var marks = new ByRefEffectMarks();

        ByRefFixtures.AssertEffects(marks.ToEffects(), [], [], []);
        Assert.Empty(marks.Callees);
    }

    [Fact]
    public void EachMarkIsItsOwnEffect()
    {
        var marks = new ByRefEffectMarks();

        marks.Write([0, 1]);
        marks.Escape([1]);
        marks.Return([2]);

        ByRefFixtures.AssertEffects(marks.ToEffects(), [0, 1], [1], [2]);
    }

    [Fact]
    public void AnUnknownUseWritesAndKeepsAllItIsGiven()
    {
        var marks = new ByRefEffectMarks();

        marks.MarkUnknown([[0], [], [2, 3]]);

        ByRefFixtures.AssertEffects(marks.ToEffects(), [0, 2, 3], [0, 2, 3], []);
    }
}
