// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The slot an instruction stores to: only a store gives one, not a load or an address.
public sealed class StoredSlotReaderTests
{
    private static readonly CilInstruction Instruction = new(0, 1, CilOperation.Nop, new CilOperand.None());

    [Theory]
    [InlineData((int)SlotAccessKind.Store, true)]
    [InlineData((int)SlotAccessKind.Load, false)]
    [InlineData((int)SlotAccessKind.Address, false)]
    public void OnlyAStoreGivesItsSlot(int kind, bool stored)
    {
        var slot = new StoredSlotReader(new Accesses(new SlotAccess((true, 3), (SlotAccessKind)kind))).Read(Instruction);

        if (stored) Assert.Equal((true, 3), slot!.Value);
        else Assert.Null(slot);
    }

    [Fact]
    public void AnInstructionThatReachesNoSlotGivesNothing() =>
        Assert.Null(new StoredSlotReader(new Accesses(null)).Read(Instruction));

    [Fact]
    public void ReadsAStoreFromTheRealAccessReader()
    {
        var store = new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(2));

        Assert.Equal((false, 2), new StoredSlotReader(new SlotAccessReader()).Read(store)!.Value);
    }

    [Fact]
    public void RejectsAMissingReader() => Assert.Throws<ArgumentNullException>(() => new StoredSlotReader(null!));

    private sealed class Accesses(SlotAccess? result) : ISlotAccessReader
    {
        public SlotAccess? Read(CilInstruction instruction) => result;
    }
}
