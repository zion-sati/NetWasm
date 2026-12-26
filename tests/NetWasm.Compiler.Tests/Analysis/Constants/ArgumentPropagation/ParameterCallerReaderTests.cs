// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static PropagationFixtures;

public sealed class ParameterCallerReaderTests
{
    // Body 0 is called; the others call.
    private static readonly ManagedMethodBody[] Bodies = [Echo(1), WithCopy(Echo(2)), Echo(3)];
    private static readonly string Callee = Bodies[0].Method.CanonicalName;

    private static ImmutableArray<ParameterCaller> Read(ConstantCallEvaluation[] calls, int[]?[] targets,
        HashSet<ScalarConstant>?[]? callerInputs = null, bool open = false, string? method = null) =>
        new ParameterCallerReader().Read(method ?? Callee, 0, Set(1), Bodies, [false, open, false], [null, callerInputs, null],
            [[], [.. calls], []], [[], targets, []]);

    private static ManagedMethodBody WithCopy(ManagedMethodBody method) =>
        Built(method.Method, method.Body with { InlinedMethods = ["copied"] });

    private static ConstantCallEvaluation Forward(int parameter) =>
        Call(Bodies[0].Method, (ScalarConstant?)null) with { ForwardedParameters = [parameter] };

    [Fact]
    public void NamesWhoCallsTheMethodWithWhatWasCopiedIntoIt()
    {
        var call = Call(Bodies[0].Method, Int(1));

        var caller = Assert.Single(Read([call, call, call, call], [[0], null, [2], [2, 0]]));
        Assert.Equal(Bodies[1].Method.CanonicalName, caller.Method);
        Assert.Equal(["copied"], caller.Inlined);
        Assert.True(caller.PassesSeen);
        Assert.Empty(Read([call], [[2]]));
        Assert.Empty(Read([call], [[0]], method: "a method no longer in the program"));
    }

    [Fact]
    public void OneCallThatPassesAnotherValueOrNoneKnownIsEnough()
    {
        var seen = Call(Bodies[0].Method, Int(1));

        Assert.False(Assert.Single(Read([Call(Bodies[0].Method, Int(2)), seen], [[0], [0]])).PassesSeen);
        Assert.False(Assert.Single(Read([seen, Call(Bodies[0].Method, (ScalarConstant?)null)], [[0], [0]])).PassesSeen);
        Assert.False(Assert.Single(Read([Call(Bodies[0].Method)], [[0]])).PassesSeen);
        Assert.False(Assert.Single(Read([Forward(-1)], [[0]])).PassesSeen);
    }

    [Fact]
    public void AParameterPassedOnPassesWhatItsMethodIsPassed()
    {
        Assert.True(Assert.Single(Read([Forward(0)], [[0]], [Set(1)])).PassesSeen);
        Assert.False(Assert.Single(Read([Forward(0)], [[0]], [Set(1, 2)])).PassesSeen);
        Assert.False(Assert.Single(Read([Forward(0)], [[0]], [null])).PassesSeen);
        Assert.False(Assert.Single(Read([Forward(0)], [[0]], [Set(1)], open: true)).PassesSeen);
        // Nothing calls the method that passes it on.
        Assert.True(Assert.Single(Read([Forward(0)], [[0]])).PassesSeen);
    }
}
