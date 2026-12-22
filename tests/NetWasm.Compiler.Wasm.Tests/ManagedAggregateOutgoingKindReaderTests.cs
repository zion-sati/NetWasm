// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ManagedAggregateOutgoingKindReaderTests
{
    private readonly ManagedAggregateOutgoingKindReader _reader = new();

    [Fact]
    public void AnInstructionBeforeAnotherLeavesWhatTheNextStartsWith() =>
        Assert.Equal([CliValueKind.I4], Read(0, new StructuredBranchExit(2, new(1))));

    [Fact]
    public void TheLastInstructionLeavesWhatTheExitsInstructionStartsWith() =>
        Assert.Equal([CliValueKind.I8], Read(1, new StructuredBranchExit(2, new(1))));

    [Fact]
    public void TheLastInstructionBeforeAFallthroughLeavesWhatTheNextBlockStartsWith() =>
        Assert.Equal([CliValueKind.F8], Read(1, new StructuredFallthroughExit(new(1))));

    [Fact]
    public void TheLastInstructionBeforeNothingLeavesNothing() =>
        Assert.Empty(Read(1, new StructuredFallthroughExit(null)));

    private ImmutableArray<CliValueKind> Read(int index, StructuredBlockExit exit)
    {
        var block = BlockMethods.Block(0, [I(0, CilOperation.Nop), I(1, CilOperation.Nop)], exit);
        var next = BlockMethods.Block(1, [I(3, CilOperation.Nop)], new StructuredTerminalExit(I(4, CilOperation.Return)))
            with
        { EntryStack = [CliValueKind.F8] };
        var method = BlockMethods.Of(block, next) with
        {
            InstructionEntryStacks = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty
                .Add(1, [CliValueKind.I4])
                .Add(2, [CliValueKind.I8]),
        };
        return _reader.Read(method, block, index);
    }
}
