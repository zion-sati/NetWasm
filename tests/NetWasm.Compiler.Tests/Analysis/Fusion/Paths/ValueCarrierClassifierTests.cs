// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class ValueCarrierClassifierTests
{
    private static readonly CliTypeIdentity Sequence = CliTypeIdentity.Named(Assembly, "Fixture", "ISequence", isValueType: false);
    private static readonly FakeTypes Types = new(
        new TypeDefinitionModel(new(Assembly, 0x02000005), "Fixture", "ISequence", false, [], []) { IsInterface = true },
        new TypeDefinitionModel(new(Assembly, 0x02000006), "Fixture", "Iterator", false, [], []) { IsAbstract = true },
        new TypeDefinitionModel(PairKey, "Fixture", "Pair", false, [], []));
    private static readonly ValueCarrierClassifier Classifier = new(new OperandMethodResolver(), Types);

    private static CilInstruction Call(CilOperation operation, CliTypeIdentity returns) => new(0, 1, operation, new CilOperand.MethodInstance(
        Method(2, "Get", isStatic: true, Other, Pair) with { Signature = MethodSignatureModel.Create(returns, [Pair]) }));

    [Theory]
    [InlineData(CilOperation.Duplicate, true)]
    [InlineData(CilOperation.CastClass, true)]
    [InlineData(CilOperation.IsInstance, true)]
    [InlineData(CilOperation.LoadField, false)]
    public void ACopyOrACastCarriesTheValue(CilOperation operation, bool carries) =>
        Assert.Equal(carries, Classifier.Carries(new(0, 1, operation, new CilOperand.None())));

    // The class of what a call returns is as open as its type: an interface, itself or of type arguments, or an abstract class.
    [Fact]
    public void ACallCarriesTheInterfaceOrAbstractClassItReturns()
    {
        Assert.True(Classifier.Carries(Call(CilOperation.Call, Sequence)));
        Assert.True(Classifier.Carries(Call(CilOperation.CallVirtual, CliTypeIdentity.GenericInstantiation(Sequence, [Int32]))));
        Assert.True(Classifier.Carries(Call(CilOperation.Call, CliTypeIdentity.Named(Assembly, "Fixture", "Iterator", isValueType: false))));
        Assert.False(Classifier.Carries(Call(CilOperation.Call, Pair)));
        Assert.False(Classifier.Carries(Call(CilOperation.Call, CliTypeIdentity.SzArray(Sequence))));
        Assert.False(Classifier.Carries(Call(CilOperation.Call, Int32)));
        Assert.False(Classifier.Carries(new(0, 1, CilOperation.Call, new CilOperand.None())));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ValueCarrierClassifier(null!, Types));
        Assert.Throws<ArgumentNullException>(() => new ValueCarrierClassifier(new OperandMethodResolver(), null!));
        Assert.Throws<ArgumentNullException>(() => Classifier.Carries(null!));
    }
}
