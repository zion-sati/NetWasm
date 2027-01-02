// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class ReceiverReferenceClassifierTests
{
    private static readonly ReceiverReferenceClassifier Classifier = new(Carriers);

    [Fact]
    public void AMethodHandsOutAReferenceInItsResult() =>
        Assert.Equal([true, true, false, false, false],
            ((CliTypeIdentity[])[To(Int32), View, Void, Cell, Object]).Select(static result => Classifier.HandsOut(Method(1, result, [], Cell))));

    // In a ref struct it is given the address of; one it is given the value of is its own.
    [Fact]
    public void AMethodHandsOutAReferenceInARefStructOfItsCaller() =>
        Assert.Equal([true, true, true, false, false, false],
            ((CliTypeIdentity[])[To(View), CliTypeIdentity.UnmanagedPointer(View), To(CliTypeIdentity.Modified(View, Object, true)), View, To(Int32), To(Cell)])
                .Select(static parameter => Classifier.HandsOut(Method(1, Void, [Int32, parameter], Cell))));

    // The instance's types decide: `T Give<T>() where T : allows ref struct`.
    [Fact]
    public void ATypeParameterIsWhatTheInstanceMakesIt()
    {
        var parameter = CliTypeIdentity.GenericParameter(true, 0);
        var declared = Method(1, parameter, [To(parameter)], Cell);

        Assert.True(Classifier.HandsOut(declared with { MethodArguments = [View], Signature = MethodSignatureModel.Create(View, To(View)) }));
        Assert.True(Classifier.HandsOut(declared with { MethodArguments = [View], Signature = MethodSignatureModel.Create(Void, To(View)) }));
        Assert.False(Classifier.HandsOut(declared with { MethodArguments = [Int32], Signature = MethodSignatureModel.Create(Int32, To(Int32)) }));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ReceiverReferenceClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => Classifier.HandsOut(null!));
    }
}
