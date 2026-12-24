// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class CallArgumentLaneFinderTests
{
    private static readonly CallArgumentLaneFinder Finder = new();

    [Fact]
    public void AStructBuiltInLanesOfItsOwnIsReadFromThoseLanes()
    {
        var call = LaneArgumentCalls.Build(forwarded: false);

        Assert.Equal(51, Finder.Find(LaneArgumentCalls.Request(call), call.Roots[1]));
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void AnArgumentForwardedWholeIsReadFromTheParametersItWasReadIn(CilOperation operation)
    {
        var call = LaneArgumentCalls.Build(forwarded: true);

        Assert.Equal(4, Finder.Find(LaneArgumentCalls.Request(call, operation), call.Roots[1]));
    }

    [Fact]
    public void AnArgumentPassedAnotherWayHasNoLane()
    {
        var call = LaneArgumentCalls.Build(forwarded: false);

        Assert.Null(Finder.Find(LaneArgumentCalls.Request(call), call.Roots[0]));
    }

    [Fact]
    public void ARootThatIsNotAFieldOfAnEvaluationStackValueHasNoLane()
    {
        var call = LaneArgumentCalls.Build(forwarded: false);
        var request = LaneArgumentCalls.Request(call);

        Assert.Null(Finder.Find(request, new(RootSourceKind.EvaluationStack, 1)));
        Assert.Null(Finder.Find(request, new(RootSourceKind.Local, 1, 4)));
    }

    [Fact]
    public void AnInstructionThatIsNoCallHasNoLane()
    {
        var call = LaneArgumentCalls.Build(forwarded: false);

        Assert.Null(Finder.Find(LaneArgumentCalls.Request(call, CilOperation.Add), call.Roots[1]));
    }

    [Fact]
    public void ACallWithNoMethodOperandHasNoLane()
    {
        var call = LaneArgumentCalls.Build(forwarded: false);
        var request = CreateInstructionRequest(CilOperation.Call, call.Stack, null, call.Context);

        Assert.Null(Finder.Find(request, call.Roots[1]));
    }

    [Fact]
    public void ALaneArgumentWithNoFieldAtTheRootsOffsetIsRejected()
    {
        var call = LaneArgumentCalls.Build(forwarded: false);

        var failure = Assert.Throws<InvalidOperationException>(() =>
            Finder.Find(LaneArgumentCalls.Request(call), new(RootSourceKind.EvaluationStack, 1, 2)));

        Assert.Contains("Argument 1 of the call at 0 is passed from lanes with no field at 2", failure.Message);
    }
}
