// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ReplacedInstructionSplicerTests
{
    private static readonly (CilOperation, CilOperand) Nop = (CilOperation.Nop, new CilOperand.None());
    private readonly ReplacedInstructionSplicer _splicer = new();

    [Fact]
    public void BranchesAndRegionsFollowWhatTheyNamed()
    {
        // 1 becomes three instructions and 2 none.
        var body = Body(new CilBuilder().Branch(CilOperation.Branch, "end").Op(CilOperation.Pop).Op(CilOperation.Pop)
            .Label("end").Return(), new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 1, 2, 2, null, null));

        var spliced = _splicer.Splice(body, new Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>> { [1] = [Nop, Nop, Nop], [2] = [] });

        Assert.Equal([CilOperation.Branch, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Return],
            spliced.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)],
            spliced.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset)));
        Assert.Equal(new CilOperand.BranchTarget(4), spliced.Instructions[0].Operand);
        var region = Assert.Single(spliced.ExceptionRegions);
        Assert.Equal((1, 3, 4, 1), (region.TryOffset, region.TryLength, region.HandlerOffset, region.HandlerLength));
    }

    // Everything remembers where it came from; only what is kept is still its call or suspension.
    [Fact]
    public void WhatReplacesACallIsNotACallOfItsSite()
    {
        var body = Body(new CilBuilder().Op(CilOperation.Call).Return());
        body = body with
        {
            Instructions = [.. body.Instructions.Select(static instruction =>
                instruction with { CallSite = 5, Suspends = true, OriginalOffset = 40 + instruction.Offset })],
        };

        var spliced = _splicer.Splice(body, new Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>> { [0] = [Nop] });

        Assert.Equal([(40, 0L, false), (41, 5L, true)],
            spliced.Instructions.Select(static instruction => (instruction.SourceOffset, instruction.CallSite, instruction.Suspends)));
    }

    // The sequence point that covers an instruction, not the instruction's own offset, gives its source line.
    [Fact]
    public void EverythingKeepsTheSequencePointThatCoversIt()
    {
        var body = Body(new CilBuilder().Op(CilOperation.Pop).Op(CilOperation.Pop).Return());
        body = body with
        {
            Instructions = [.. body.Instructions.Select(static instruction =>
                instruction with { SequencePointOffset = instruction.Offset == 2 ? null : 30 + instruction.Offset })],
        };

        var spliced = _splicer.Splice(body, new Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>> { [0] = [Nop, Nop] });

        Assert.Equal([30, 30, 31, 2], spliced.Instructions.Select(static instruction => instruction.LineOffset));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _splicer.Splice(null!, ImmutableDictionary<int, ImmutableArray<(CilOperation, CilOperand)>>.Empty));
        Assert.Throws<ArgumentNullException>(() => _splicer.Splice(Body(new CilBuilder().Return()), null!));
    }
}
