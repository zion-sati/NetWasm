// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class CallWindowFinderTests
{
    private sealed class Refusing(params int[] indices) : IWindowOperandRefuser
    {
        public bool Refuses(CallHoistingState state, int index, HashSet<(bool Argument, int Index)> written) => indices.Contains(index);
    }

    private static readonly HashSet<(bool Argument, int Index)> Written = [];

    private static int? Find(CilInstruction[] code, int call, int count, Dictionary<int, int?>? windows = null, int start = 0,
        IWindowOperandRefuser? refuser = null, Action<CallHoistingState>? configure = null)
    {
        var state = State(code);
        configure?.Invoke(state);
        return new CallWindowFinder(refuser ?? new Refusing()).Find(state, start, call, count, Written, windows ?? []);
    }

    [Fact]
    public void ACallOfOneConstantArgumentHasThatArgumentsInstructionAsItsWindow() =>
        Assert.Equal(1, Find([Arg(0), Arg(1), Call(Sqrt)], 2, 1));

    [Fact]
    public void ACallOfTwoArgumentsStartsAtTheFirst() =>
        Assert.Equal(0, Find([Arg(0), Arg(1), Call(Pow)], 2, 2));

    [Fact]
    public void ArithmeticThatTakesTwoValuesAndLeavesOneIsPartOfTheWindow() =>
        Assert.Equal(0, Find([Arg(0), Arg(1), I(CilOperation.Add), Call(Sqrt)], 3, 1));

    [Fact]
    public void AConversionOfOneValueIsPartOfTheWindow() =>
        Assert.Equal(0, Find([Arg(0), I(CilOperation.ConvertFloat64), Call(Sqrt)], 2, 1));

    [Fact]
    public void AnInstructionOutsideTheWindowKindsEndsTheSearch() =>
        Assert.Null(Find([Arg(0), I(CilOperation.Pop), Call(Sqrt)], 2, 1));

    [Fact]
    public void AnOperandTheRefuserRefusesEndsTheSearch() =>
        Assert.Null(Find([Arg(0), Call(Sqrt)], 1, 1, refuser: new Refusing(0)));

    [Fact]
    public void TheWindowNeverReachesBelowTheLoopsStart()
    {
        Assert.Null(Find([Arg(0), Arg(1), Call(Pow)], 2, 2, start: 1));
        Assert.Null(Find([Arg(0), Call(Sqrt)], 1, 1, start: 1));
    }

    [Fact]
    public void ACallWithNoArgumentsHasNoWindow() =>
        Assert.Null(Find([Call(Sqrt)], 0, 0));

    [Fact]
    public void ACallAnEnclosingLoopMovedIsOneValueFromItsFirstInstruction() =>
        Assert.Equal(0, Find([Arg(0), Call(Sqrt), Arg(1), Call(Pow)], 3, 2, configure: static state => state.Hoisted[1] = 0));

    [Fact]
    public void AMovedCallThatDoesNotCompleteTheArgumentsLeavesTheWindowOpenBelowIt() =>
        Assert.Null(Find([Arg(0), Call(Sqrt), Arg(1), Call(Pow)], 3, 3, configure: static state => state.Hoisted[1] = 0));

    [Fact]
    public void ACallLookedAtBeforeIsOneValueFromItsOwnWindow() =>
        Assert.Equal(0, Find([Arg(0), Call(Sqrt), Arg(1), Call(Pow)], 3, 2, new() { [1] = 0 }));

    [Fact]
    public void ACallLookedAtBeforeThatCompletesNoArgumentsLeavesTheWindowOpenBelowIt() =>
        Assert.Null(Find([Arg(0), Call(Sqrt), Arg(1), Call(Pow)], 3, 3, new() { [1] = 0 }));

    [Fact]
    public void ACallLookedAtBeforeWithNoWindowHasNone() =>
        Assert.Null(Find([Arg(0), Call(Sqrt), Call(Sqrt)], 2, 1, new() { [1] = null }));

    [Fact]
    public void RejectsAMissingRefuser() =>
        Assert.Throws<ArgumentNullException>(() => new CallWindowFinder(null!));
}
