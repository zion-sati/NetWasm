// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The slots a range of instructions writes: a store, or an address taken, of a local or an argument.
public sealed class WrittenSlotFinderTests
{
    private readonly WrittenSlotFinder _finder = new();

    [Theory]
    [InlineData(CilOperation.StoreLocal, false)]
    [InlineData(CilOperation.LoadLocalAddress, false)]
    [InlineData(CilOperation.StoreArgument, true)]
    [InlineData(CilOperation.LoadArgumentAddress, true)]
    public void AStoreOrAnAddressOfASlotWritesIt(CilOperation operation, bool argument)
    {
        var written = _finder.Find(Body((operation, 3)), 0, 0);

        Assert.Equal([(argument, 3)], written);
    }

    // A load reads, and an argument 3 is no local 3.
    [Fact]
    public void LoadsAndOtherInstructionsWriteNothing()
    {
        var written = _finder.Find(Body((CilOperation.LoadLocal, 1), (CilOperation.LoadArgument, 2), (CilOperation.Add, 0), (CilOperation.Nop, 0)), 0, 3);

        Assert.Empty(written);
    }

    [Fact]
    public void ALocalAndAnArgumentOfOneIndexAreTwoSlots()
    {
        var written = _finder.Find(Body((CilOperation.StoreLocal, 2), (CilOperation.StoreArgument, 2), (CilOperation.StoreLocal, 2)), 0, 2);

        Assert.Equal(2, written.Count);
        Assert.Contains((false, 2), written);
        Assert.Contains((true, 2), written);
    }

    // The range is inclusive at both ends and nothing outside it counts.
    [Fact]
    public void OnlyTheRangeIsRead()
    {
        var body = Body((CilOperation.StoreLocal, 0), (CilOperation.StoreLocal, 1), (CilOperation.StoreLocal, 2), (CilOperation.StoreLocal, 3));

        Assert.Equal([(false, 1), (false, 2)], _finder.Find(body, 1, 2).Order());
    }

    private static ImmutableArray<CilInstruction> Body(params (CilOperation Operation, int Slot)[] instructions) =>
    [
        .. instructions.Select(static (instruction, index) => new CilInstruction(index, index + 1, instruction.Operation,
            instruction.Operation is CilOperation.Add or CilOperation.Nop
                ? new CilOperand.None()
                : new CilOperand.Index(instruction.Slot))),
    ];
}
