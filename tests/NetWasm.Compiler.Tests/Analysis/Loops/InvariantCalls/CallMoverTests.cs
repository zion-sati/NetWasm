// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class CallMoverTests
{
    private sealed class RecordingWindows : IWindowCopier
    {
        public List<(int First, int Call)> Copied { get; } = [];

        public void Copy(CallHoistingState state, int first, int call, List<CilInstruction> prefix)
        {
            Copied.Add((first, call));
            prefix.Add(I(CilOperation.LoadInt32, first));
            prefix.Add(I(CilOperation.LoadInt32, call));
            state.Replacements[first] = [];
        }
    }

    private static readonly CilInstruction[] Code = [I(CilOperation.Nop), Arg(0), Call(Sqrt), Arg(1), Call(SqrtF), I(CilOperation.Pop)];

    [Fact]
    public void AMovedCallsWindowGoesAheadOfTheJumpAndItsValueIsStoredInANewLocalReadWhereTheWindowWas()
    {
        var state = State(Code);
        var windows = new RecordingWindows();

        new CallMover(windows).Move(state, 0, [new(1, 2, Sqrt)]);

        Assert.Equal([(1, 2)], windows.Copied);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.Nop],
            state.Replacements[0].Select(static instruction => instruction.Operation));
        Assert.Equal(2, ((CilOperand.Index)state.Replacements[0][2].Operand).Value);
        Assert.Equal([CilOperation.LoadLocal], state.Replacements[1].Select(static instruction => instruction.Operation));
        Assert.Equal(2, ((CilOperand.Index)state.Replacements[1][0].Operand).Value);
        Assert.Equal(1, state.Hoisted[2]);
        Assert.Equal([CliValueKind.I4, CliValueKind.F8, CliValueKind.F8], state.Locals.ToImmutable());
        Assert.Equal([CliTypeIdentity.Primitive("i4", CliValueKind.I4), Float64, Float64], state.LocalTypes.ToImmutable());
    }

    [Fact]
    public void ASingleFloatCallsValueHasASingleFloatLocal()
    {
        var state = State(Code);

        new CallMover(new RecordingWindows()).Move(state, 0, [new(3, 4, SqrtF)]);

        Assert.Equal(CliValueKind.F4, state.Locals[^1]);
        Assert.Equal(Float32, state.LocalTypes[^1]);
    }

    [Fact]
    public void EachCallGetsItsOwnLocalInTheOrderTheyAreGiven()
    {
        var state = State(Code);

        new CallMover(new RecordingWindows()).Move(state, 0, [new(1, 2, Sqrt), new(3, 4, SqrtF)]);

        Assert.Equal([2, 3], state.Replacements[1].Concat(state.Replacements[3])
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
        Assert.Equal(
            [CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.Nop],
            state.Replacements[0].Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void NothingMovedChangesNothing()
    {
        var state = State(Code);

        new CallMover(new RecordingWindows()).Move(state, 0, []);

        Assert.False(state.HasReplacements);
        Assert.Equal(2, state.Locals.Count);
        Assert.Empty(state.Hoisted);
    }

    [Fact]
    public void RejectsAMissingCopier() =>
        Assert.Throws<ArgumentNullException>(() => new CallMover(null!));
}
