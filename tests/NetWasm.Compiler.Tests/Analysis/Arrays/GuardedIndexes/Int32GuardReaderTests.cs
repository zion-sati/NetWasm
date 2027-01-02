// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

public sealed class Int32GuardReaderTests
{
    private static readonly ArrayIndexGuard Guard = new(1, ArgumentBound);

    [Fact]
    public void AComparisonOfTwoInt32ValuesIsRead()
    {
        var flow = Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6, CliValueKind.I4, CliValueKind.I4);
        var (guards, exposed) = (new Guards(), new HashSet<Slot>());

        Assert.Equal(Guard, new Int32GuardReader(guards).Read(flow, Block(flow, 4), exposed));
        Assert.Equal([(flow, Block(flow, 4), exposed)], guards.Asked);
    }

    // An index widened for the comparison, or one of its own wider kind, isn't the value the access takes.
    [Theory]
    [InlineData(CliValueKind.NativeInt, CliValueKind.I4)]
    [InlineData(CliValueKind.I4, CliValueKind.NativeInt)]
    [InlineData(CliValueKind.NativeInt, CliValueKind.NativeInt)]
    [InlineData(CliValueKind.I8, CliValueKind.I8)]
    public void AnyOtherComparisonIsNot(CliValueKind below, CliValueKind top)
    {
        var flow = Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6, below, top);
        var guards = new Guards();

        Assert.Null(new Int32GuardReader(guards).Read(flow, Block(flow, 4), new HashSet<Slot>()));
        Assert.Empty(guards.Asked);
    }

    [Fact]
    public void ABlockThatEndsWithoutAComparisonIsNot()
    {
        var flow = Flow([Op(CilOperation.Return)]);

        Assert.Null(new Int32GuardReader(new Guards()).Read(flow, Block(flow, 0), new HashSet<Slot>()));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var flow = Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6);
        var reader = new Int32GuardReader(new Guards());

        Assert.Throws<ArgumentNullException>(() => new Int32GuardReader(null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, Block(flow, 4), new HashSet<Slot>()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(flow, null!, new HashSet<Slot>()));
    }

    private sealed class Guards : IArrayIndexGuardReader
    {
        public List<(ValidatedControlFlowGraph, BasicBlock, IReadOnlySet<Slot>)> Asked { get; } = [];

        public ArrayIndexGuard? Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed)
        {
            Asked.Add((controlFlow, block, exposed));
            return Guard;
        }
    }
}
