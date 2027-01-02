// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks;

public sealed class SlotCopyRecorderTests
{
    private static readonly Slot A = (false, 0);
    private static readonly Slot B = (false, 1);
    private static readonly Slot C = (true, 0);
    private static readonly SlotCopyRecorder Recorder = new();

    [Fact]
    public void CopiesOfCopiesHoldTheSameValue()
    {
        var copies = new Dictionary<Slot, HashSet<Slot>>();
        Recorder.Record(copies, B, A);
        Recorder.Record(copies, C, B);

        Assert.Equal([A, B, C], copies[A].Order());
        Assert.Equal(copies[A], copies[C]);
    }

    // A slot stored again holds a new value; the others still hold the old one, whichever they were copied from.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStoredSlotLeavesTheOthers(bool toAnotherCopy)
    {
        var copies = new Dictionary<Slot, HashSet<Slot>>();
        Recorder.Record(copies, B, A);
        Recorder.Record(copies, C, A);
        Recorder.Record(copies, A, toAnotherCopy ? (false, 9) : null);

        Assert.Equal([B, C], copies[B].Order());
        Assert.Equal(toAnotherCopy, copies.TryGetValue(A, out var same));
        if (toAnotherCopy) Assert.Equal([A, (false, 9)], same!.Order());
    }

    [Fact]
    public void AStoreOfTheSlotsOwnValueChangesNothing()
    {
        var copies = new Dictionary<Slot, HashSet<Slot>>();
        Recorder.Record(copies, B, A);
        Recorder.Record(copies, B, B);
        Recorder.Record(copies, B, A);

        Assert.Equal([A, B], copies[B].Order());
    }

    [Fact]
    public void RejectsNull() => Assert.Throws<ArgumentNullException>(() => Recorder.Record(null!, A, B));
}
