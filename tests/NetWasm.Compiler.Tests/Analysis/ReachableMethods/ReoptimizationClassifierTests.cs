// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// A body a whole-program reduction rewrote is optimized again when it asks, when it reads the awaited task through its address
// and when it names a GetType() exactly.
public sealed class ReoptimizationClassifierTests
{
    private readonly ReoptimizationClassifier _classifier = new();

    [Fact]
    public void ABodyThatAsksToBeOptimizedAgainIs() =>
        Assert.True(_classifier.Needs(Straight(1) with { OptimizesAgain = true }));

    [Fact]
    public void AnOrdinaryBodyIsNot() => Assert.False(_classifier.Needs(Straight(3)));

    [Theory]
    [InlineData("IsCompletedAt", true)]
    [InlineData("GetResultAt", true)]
    [InlineData("IsCompleted", false)]
    [InlineData("GetResult", false)]
    public void ACallOfTheAwaitedTaskAtItsAddressIs(string name, bool expected) =>
        Assert.Equal(expected, _classifier.Needs(Body(At(0, CilOperation.Call, new CilOperand.MethodInstance(Callee(name))), At(1, CilOperation.Return))));

    [Fact]
    public void AVirtualCallOfThoseMethodsIsNot() =>
        Assert.False(_classifier.Needs(Body(At(0, CilOperation.CallVirtual, new CilOperand.MethodInstance(Callee("IsCompletedAt"))), At(1, CilOperation.Return))));

    [Fact]
    public void ACallOfAnythingElseIsNot() =>
        Assert.False(_classifier.Needs(Body(At(0, CilOperation.Call, new CilOperand.Index(0)), At(1, CilOperation.Return))));

    [Fact]
    public void AGetTypeOfAnExactTypeIs() =>
        Assert.True(_classifier.Needs(Body(At(0, CilOperation.GetObjectType, new CilOperand.ExactType(Type("A"))), At(1, CilOperation.Return))));

    [Fact]
    public void AGetTypeOfAnyTypeIsNot() =>
        Assert.False(_classifier.Needs(Body(At(0, CilOperation.GetObjectType), At(1, CilOperation.Return))));

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => _classifier.Needs(null!));
}
