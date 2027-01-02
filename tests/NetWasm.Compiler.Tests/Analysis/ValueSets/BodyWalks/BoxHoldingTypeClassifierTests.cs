// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class BoxHoldingTypeClassifierTests
{
    private static readonly AssemblyIdentity Core = new(CoreLibrary.Name);
    private readonly BoxHoldingTypeClassifier _classifier = new(new Definitions());

    [Theory]
    [InlineData("Object", true)]
    [InlineData("ValueType", true)]
    [InlineData("Enum", true)]
    [InlineData("Exception", false)]
    public void OnlyTheBaseClassesOfStructsHoldABox(string name, bool holds) =>
        Assert.Equal(holds, _classifier.Classify(CliTypeIdentity.Named(Core, "System", name, false)));

    [Fact]
    public void AnInterfaceMayHoldABoxAndTheProgramsClassMayNot()
    {
        Assert.True(_classifier.Classify(Face));
        Assert.False(_classifier.Classify(Node));
        Assert.False(_classifier.Classify(CliTypeIdentity.GenericInstantiation(Node, [Int])));
        Assert.False(_classifier.Classify(CliTypeIdentity.Named(new("Values"), "System", "ValueType", false)));
    }

    [Fact]
    public void ATypeOfAnotherShapeIsTakenToHoldOne()
    {
        Assert.True(_classifier.Classify(AnyObject));
        Assert.True(_classifier.Classify(CliTypeIdentity.GenericParameter(false, 0)));
    }

    [Fact]
    public void TheTypeIsRequired() => Assert.Throws<ArgumentNullException>("type", () => _classifier.Classify(null!));
}
