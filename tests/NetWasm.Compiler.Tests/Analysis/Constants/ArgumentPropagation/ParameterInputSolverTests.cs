// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ParameterInputSolverTests
{
    private static readonly MethodInstanceModel Callee = Static(1, CliValueKind.I4);

    private static HashSet<ScalarConstant>?[]?[] Solve(ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] reached,
        bool[]? open = null)
    {
        var solver = new ParameterInputSolver();
        return solver.Solve(calls, reached, open ?? new bool[calls.Length]);
    }

    private static ConstantCallEvaluation Forward(int parameter) =>
        Call(Callee, (ScalarConstant?)null) with { ForwardedParameters = [parameter] };

    [Fact]
    public void GathersTheConstantsEachDirectCallPasses()
    {
        var inputs = Solve([[Call(Callee, Int(5)), Call(Callee, Int(6)), Call(Callee, Int(5))], []], [[[1], [1], null], []]);

        Assert.Null(inputs[0]);
        Assert.Equal([5, 6], Values(inputs[1]![0]));
    }

    [Fact]
    public void GivesUpAParameterACallPassesSomethingElse()
    {
        var inputs = Solve([[Call(Callee, (ScalarConstant?)null), Call(Callee, Int(5))], []], [[[1], [1]], []]);

        Assert.Null(inputs[1]![0]);
    }

    [Fact]
    public void GivesUpAParameterPastTheMostValuesItTracks()
    {
        ImmutableArray<ConstantCallEvaluation> Passing(int count) => [.. Enumerable.Range(0, count).Select(value => Call(Callee, Int(value)))];
        int[]?[] ToFirst(int count) => [.. Enumerable.Repeat<int[]?>([1], count)];

        var kept = Solve([Passing(ParameterInputSolver.MaximumValues), []], [ToFirst(ParameterInputSolver.MaximumValues), []]);
        var given = Solve([Passing(ParameterInputSolver.MaximumValues + 2), []], [ToFirst(ParameterInputSolver.MaximumValues + 2), []]);

        Assert.Equal(ParameterInputSolver.MaximumValues, kept[1]![0]!.Count);
        Assert.Null(given[1]![0]);
    }

    [Fact]
    public void PassesOnWhatAForwardedParameterHoldsUntilNothingGrows()
    {
        // 0 passes 5 to 2; 2 passes its parameter to 1; 1 passes its own on to 3, which is worked out again once 1's grows.
        var inputs = Solve(
            [[Call(Callee, Int(5))], [Forward(0)], [Forward(0), Forward(0)], []],
            [[[2]], [[3]], [[1], [1]], []]);

        Assert.Equal([5], Values(inputs[1]![0]));
        Assert.Equal([5], Values(inputs[3]![0]));
    }

    [Fact]
    public void GivesUpWhatIsForwardedFromAnOpenOrUnknownParameter()
    {
        var open = Solve([[Call(Callee, Int(5))], [Forward(0)], []], [[[1]], [[2]], []], [false, true, false]);
        var unknown = Solve([[Call(Callee, (ScalarConstant?)null)], [Forward(0), Forward(0)], [Forward(0)]], [[[1]], [[2], [2]], [[2]]]);

        Assert.Null(open[2]![0]);
        Assert.Null(unknown[2]![0]);
    }

    [Fact]
    public void GivesUpAForwardedSetThatGrowsPastTheMostValues()
    {
        ImmutableArray<ConstantCallEvaluation> first =
            [.. Enumerable.Range(0, ParameterInputSolver.MaximumValues).Select(value => Call(Callee, Int(value)))];
        var inputs = Solve(
            [[.. first, Call(Callee, Int(100))], [Forward(0)], []],
            [[.. Enumerable.Repeat<int[]?>([1], first.Length), [2]], [[2]], []]);

        Assert.Null(inputs[2]![0]);
    }

    [Fact]
    public void RejectsCallsThatDisagreeOnTheirTargetsSignature()
    {
        Assert.Throws<InvalidOperationException>(() => Solve([[Call(Callee, Int(1)), Call(Callee, Int(1), Int(2))], []], [[[1], [1]], []]));
    }

    [Fact]
    public void AForwardedObjectLosesItsClassWhereAnotherCallerPassesOneOfAnother()
    {
        var text = new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
        var number = new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("int32", CliValueKind.I4, isValueType: true));

        // 0 passes a string to 1 and 2; 1 passes its own on to 2, and 3 passes 1 a number.
        var inputs = Solve(
            [[Call(Callee, text), Call(Callee, text)], [Forward(0)], [], [Call(Callee, number)]],
            [[[1], [2]], [[2]], [], [[1]]]);

        Assert.Equal([new ScalarConstant.ObjectOfSeveralTypes()], inputs[1]![0]!);
        Assert.Equal([new ScalarConstant.ObjectOfSeveralTypes()], inputs[2]![0]!);
    }
}
