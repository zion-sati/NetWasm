// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class EmptyCleanupClassifierTests
{
    private static readonly MethodInstanceModel Declared = Method(0x21, "Dispose", isStatic: false, Other);

    private static CilInstruction Call(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("a nop", true)]
    [InlineData("a store", false)]
    [InlineData("no body", false)]
    public void ACleanupWithNothingToRunIsEmpty(string runs, bool isEmpty)
    {
        var code = runs switch
        {
            "a nop" => new CilBuilder().Op(CilOperation.Nop),
            "a store" => new CilBuilder().StoreState(0),
            _ => new CilBuilder(),
        };
        var bodies = runs == "no body" ? new NamedBodies() : new NamedBodies((Dispose, Body(code.Return())));

        Assert.Equal(isEmpty, new EmptyCleanupClassifier(new OperandMethodResolver(), new Targets(), bodies)
            .IsEmpty(Call(CilOperation.CallVirtual, new CilOperand.MethodInstance(Declared)), Pair));
    }

    [Fact]
    public void ACallOfAnUnknownMethodIsNotEmpty()
    {
        var classifier = new EmptyCleanupClassifier(new OperandMethodResolver(), new Targets(), new NamedBodies((Dispose, Body(new CilBuilder().Return()))));

        Assert.False(classifier.IsEmpty(Call(CilOperation.Call, new CilOperand.MethodInstance(Declared)), Pair));
        Assert.False(classifier.IsEmpty(Call(CilOperation.CallVirtual, new CilOperand.None()), Pair));
        Assert.False(classifier.IsEmpty(Call(CilOperation.CallVirtual, new CilOperand.MethodInstance(Declared)), Other));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (methods, targets, bodies) = (new OperandMethodResolver(), new Targets(), new NamedBodies());
        Assert.Throws<ArgumentNullException>(() => new EmptyCleanupClassifier(null!, targets, bodies));
        Assert.Throws<ArgumentNullException>(() => new EmptyCleanupClassifier(methods, null!, bodies));
        Assert.Throws<ArgumentNullException>(() => new EmptyCleanupClassifier(methods, targets, null!));
        Assert.Throws<ArgumentNullException>(() => new EmptyCleanupClassifier(methods, targets, bodies).IsEmpty(Call(CilOperation.CallVirtual, new CilOperand.None()), null!));
    }

    // Only a Pair's own is known.
    private sealed class Targets : IExactTargetResolver
    {
        public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) => declaration == Declared && receiver.Equals(Pair) ? Dispose : null;
    }
}
