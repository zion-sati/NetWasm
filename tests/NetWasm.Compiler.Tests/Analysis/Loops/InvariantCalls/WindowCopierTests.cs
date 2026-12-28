// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class WindowCopierTests
{
    [Fact]
    public void CopiesEachInstructionOfTheWindowAheadOfTheLoopAndLeavesNothingWhereItWas()
    {
        var state = State([Arg(0), Arg(1), Call(Pow), I(CilOperation.Pop)]);
        var prefix = new List<CilInstruction>();

        new WindowCopier().Copy(state, 0, 2, prefix);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.Call], prefix.Select(static instruction => instruction.Operation));
        Assert.All(prefix, static instruction => Assert.Equal((0, 1), (instruction.Offset, instruction.NextOffset)));
        Assert.Equal([state.Instructions[0].Operand, state.Instructions[1].Operand, state.Instructions[2].Operand], prefix.Select(static instruction => instruction.Operand));
        Assert.Equal([[], [], [], [state.Instructions[3]]], state.Replacements.Select(static list => list.ToArray()));
        Assert.Equal([0, 1, 2], state.Claimed.Order());
    }

    [Fact]
    public void ACopyKeepsTheCallSiteAndTheMethodsItWasInlinedThrough()
    {
        var state = State([Arg(0), Call(Sqrt)]);
        var stamped = state.Instructions.Select(static (instruction, index) => instruction with
        {
            CallSite = 500 + index,
            InlinedFrom = new InlineChain($"Stamp{index}", null),
            SequencePointOffset = 70 + index,
        }).ToImmutableArray();
        var stampedState = new CallHoistingState(state.Body with { Instructions = stamped }, state.Landed, state.Exposed);
        var prefix = new List<CilInstruction>();

        new WindowCopier().Copy(stampedState, 0, 1, prefix);

        Assert.Equal([500L, 501L], prefix.Select(static instruction => instruction.CallSite));
        Assert.Equal(["Stamp0", "Stamp1"], prefix.Select(static instruction => instruction.InlinedFrom!.Method));
        Assert.Equal([70, 71], prefix.Select(static instruction => instruction.LineOffset));
    }

    [Fact]
    public void AnInstructionAnEnclosingLoopMovedGoesAheadAsWhatReplacedIt()
    {
        var state = State([Arg(0), Call(Sqrt), Arg(1), Call(Pow)]);
        var replacements = state.Replacements;
        var load = Local(1);
        replacements[0] = [load];
        replacements[1] = [];
        state.Claimed.UnionWith([0, 1]);
        var prefix = new List<CilInstruction>();

        new WindowCopier().Copy(state, 0, 3, prefix);

        Assert.Equal([CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.Call], prefix.Select(static instruction => instruction.Operation));
        Assert.Same(load, prefix[0]);
        Assert.Equal([[], [], [], []], state.Replacements.Select(static list => list.ToArray()));
        Assert.Equal([0, 1, 2, 3], state.Claimed.Order());
    }
}
