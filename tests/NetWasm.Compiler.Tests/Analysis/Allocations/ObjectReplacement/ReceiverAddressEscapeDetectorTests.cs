// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ReceiverAddressEscapeDetectorTests
{
    private static readonly CliTypeIdentity Span = CliTypeIdentity.Named(Assembly, "Fixture", "Span", isValueType: true);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private readonly ReceiverAddressEscapeDetector _detector = new(
        new FakeTypes(new TypeDefinitionModel(new(Assembly, 0x02000009), "Fixture", "Span", true, [], []) { IsByRefLike = true }));

    private bool Detect(CliTypeIdentity result, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(result, parameters);
        return _detector.Detect(new(new(new(Assembly, 0x06000001), PointKey, "Run", false, signature, 1), Point, [], signature));
    }

    [Fact]
    public void AMethodThatLeavesNoAddressKeepsNone()
    {
        Assert.False(Detect(Void));
        Assert.False(Detect(Point, Int32, Point, Pair));
        // The callee's own copy of a ref struct, and references to values that hold no address.
        Assert.False(Detect(Int32, Span, CliTypeIdentity.ManagedByReference(Int32), CliTypeIdentity.ManagedByReference(Point)));
        Assert.False(Detect(CliTypeIdentity.SzArray(Int32)));
    }

    [Fact]
    public void AReturnedReferenceOrRefStructMayHoldTheAddress()
    {
        Assert.True(Detect(CliTypeIdentity.ManagedByReference(Int32)));
        Assert.True(Detect(Span));
        Assert.True(Detect(CliTypeIdentity.GenericInstantiation(Span, [Int32])));
    }

    [Fact]
    public void AReferenceToARefStructMayTakeTheAddress() =>
        Assert.True(Detect(Void, Int32, CliTypeIdentity.ManagedByReference(Span)));

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _detector.Detect(null!));
        Assert.Throws<ArgumentNullException>(() => new ReceiverAddressEscapeDetector(null!));
    }
}
