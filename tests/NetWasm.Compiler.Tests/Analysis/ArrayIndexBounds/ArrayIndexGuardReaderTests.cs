// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The bound a block's branch gives along one of its edges, over what the stack holds where the branch starts.
public sealed class ArrayIndexGuardReaderTests
{
    private static readonly ArrayStackValue Index = new(ArrayStackValueKind.Slot, (true, 1));
    private static readonly ArrayStackValue Length = new(ArrayStackValueKind.Length, (true, 0));

    // bge.un and ble.un hold where they are not taken, blt.un and bgt.un where they are; bgt.un and ble.un put the length first.
    [Theory]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, false, 5)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, false, 6)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, true, 6)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, true, 5)]
    public void ABranchBoundsTheIndexAlongTheEdgeWhereItHolds(CilOperation branch, bool lengthFirst, int successorOffset)
    {
        var flow = Guarded(branch, 6);
        var values = new Values(lengthFirst ? [Length, Index] : [Index, Length]);

        var guard = Read(flow, values);

        Assert.Equal(new ArrayIndexGuard(BlockAt(flow, successorOffset), ArgumentBound), guard);
        Assert.Equal(1, values.Calls);
    }

    [Fact]
    public void AnythingButAnUnsignedComparisonBranchBoundsNothing()
    {
        var flow = Flow([Op(CilOperation.Nop), Op(CilOperation.BranchIfGreaterThanOrEqualSigned, Tgt(3), Integer, Integer),
            Op(CilOperation.Nop), Op(CilOperation.Return)]);
        var values = new Values([Index, Length]);

        Assert.Null(Read(flow, values, offset: 1));
        Assert.Equal(0, values.Calls);
    }

    [Theory]
    [InlineData(CliValueKind.I4, CliValueKind.I4)]
    [InlineData(CliValueKind.NativeInt, CliValueKind.I4)]
    [InlineData(CliValueKind.I4, CliValueKind.NativeInt)]
    [InlineData(CliValueKind.NativeInt, CliValueKind.NativeInt)]
    public void Int32AndNativeIntOperandsAreCompared(CliValueKind below, CliValueKind top) =>
        Assert.NotNull(Read(Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6, below, top), new Values([Index, Length])));

    [Theory]
    [InlineData(CliValueKind.I8, CliValueKind.I4)]
    [InlineData(CliValueKind.I4, CliValueKind.I8)]
    [InlineData(CliValueKind.ManagedAddress, CliValueKind.NativeInt)]
    [InlineData(CliValueKind.NativeInt, CliValueKind.ManagedAddress)]
    public void AnyOtherOperandKindBoundsNothingAndTheStackIsNotRead(CliValueKind below, CliValueKind top)
    {
        var values = new Values([Index, Length]);

        Assert.Null(Read(Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6, below, top), values));
        Assert.Equal(0, values.Calls);
    }

    [Fact]
    public void FewerThanTwoValuesBoundNothing() =>
        Assert.Null(Read(Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6), new Values([Length])));

    [Theory]
    [InlineData((int)ArrayStackValueKind.Unknown, (int)ArrayStackValueKind.Length)]
    [InlineData((int)ArrayStackValueKind.Length, (int)ArrayStackValueKind.Length)]
    [InlineData((int)ArrayStackValueKind.Slot, (int)ArrayStackValueKind.Slot)]
    [InlineData((int)ArrayStackValueKind.Slot, (int)ArrayStackValueKind.Unknown)]
    public void OnlyASlotsValueAgainstASlotsArrayLengthBoundsAnything(int index, int length) =>
        Assert.Null(Read(Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6),
            new Values([new((ArrayStackValueKind)index, (true, 1)), new((ArrayStackValueKind)length, (true, 0))])));

    [Fact]
    public void ABranchWhoseEdgesMeetBoundsNothing() =>
        Assert.Null(Read(Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 5), new Values([Index, Length])));

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var flow = Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6);
        var reader = new ArrayIndexGuardReader(new Values([]));
        var block = Block(flow, 4);
        var exposed = new HashSet<Slot>();

        Assert.Throws<ArgumentNullException>(() => new ArrayIndexGuardReader(null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, block, exposed));
        Assert.Throws<ArgumentNullException>(() => reader.Read(flow, null!, exposed));
        Assert.Throws<ArgumentNullException>(() => reader.Read(flow, block, null!));
    }

    private static ArrayIndexGuard? Read(ValidatedControlFlowGraph flow, Values values, int offset = 4) =>
        new ArrayIndexGuardReader(values).Read(flow, Block(flow, offset), new HashSet<Slot>());

    private sealed class Values(IReadOnlyList<ArrayStackValue> values) : IArrayStackValueReader
    {
        public int Calls { get; private set; }

        public IReadOnlyList<ArrayStackValue> Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed)
        {
            Calls++;
            return values;
        }
    }
}
