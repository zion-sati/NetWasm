// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

public sealed class ForwardedCallFinderTests
{
    private static readonly MethodSignatureModel OneArgument = new(IntType, [Pair]);
    private static readonly MethodSignatureModel TwoArguments = new(IntType, [Pair, IntType]);

    private static CilInstruction Call(int offset, MethodSignatureModel signature, CilOperation operation = CilOperation.Call) =>
        At(offset, operation, new CilOperand.MethodInstance(Instance(signature)));

    private static ForwardedCall? Find(bool hasBody, params CilInstruction[] instructions) =>
        new ForwardedCallFinder(new CallsThatHaveBodies(hasBody), new LanePreservationClassifier()).Find([.. instructions], 0);

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void ACallRightAfterTheLoadTakesItAsItsOnlyArgument(CilOperation operation)
    {
        var found = Find(true, Arg(0, CilOperation.LoadArgument), Call(1, OneArgument, operation));

        Assert.Equal(new ForwardedCall(1, 0), found);
    }

    [Fact]
    public void TheLoadIsTheCallsFirstArgumentWhenAValueIsPushedAfterIt()
    {
        var found = Find(true, Arg(0, CilOperation.LoadArgument), At(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Call(2, TwoArguments));

        Assert.Equal(new ForwardedCall(2, 0), found);
    }

    [Fact]
    public void TheLoadIsTheCallsLastArgumentWhenNothingIsPushedAfterIt()
    {
        var found = Find(true, Arg(0, CilOperation.LoadArgument), Call(1, TwoArguments));

        Assert.Equal(new ForwardedCall(1, 1), found);
    }

    [Fact]
    public void ACallWithNoBodyIsNotForwardedTo() =>
        Assert.Null(Find(false, Arg(0, CilOperation.LoadArgument), Call(1, OneArgument)));

    [Fact]
    public void ACallThatTakesNothingOfTheLoadIsNotForwardedTo() =>
        Assert.Null(Find(true, Arg(0, CilOperation.LoadArgument), At(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Call(2, OneArgument)));

    [Fact]
    public void ACallWithoutAMethodOperandIsNotForwardedTo() =>
        Assert.Null(Find(true, Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Call)));

    [Fact]
    public void AnInstructionThatMayCollectEndsTheSearch() =>
        Assert.Null(Find(true, Arg(0, CilOperation.LoadArgument), At(1, CilOperation.NewObject), Call(2, OneArgument)));

    [Fact]
    public void AnInstructionThatTakesMoreThanTheLoadLeftEndsTheSearch() =>
        Assert.Null(Find(true, Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Pop), At(2, CilOperation.Pop), Call(3, OneArgument)));

    [Fact]
    public void AnEndWithNoCallIsNoForwardedCall() =>
        Assert.Null(Find(true, Arg(0, CilOperation.LoadArgument), At(1, CilOperation.Nop)));

    [Fact]
    public void RejectsAMissingClassifier()
    {
        Assert.Throws<ArgumentNullException>(() => new ForwardedCallFinder(null!, new LanePreservationClassifier()));
        Assert.Throws<ArgumentNullException>(() => new ForwardedCallFinder(new CallsThatHaveBodies(true), null!));
    }
}
