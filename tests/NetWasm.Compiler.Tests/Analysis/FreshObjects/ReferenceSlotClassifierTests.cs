// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static ObjectReplacementFixtures;

public sealed class ReferenceSlotClassifierTests
{
    private static readonly CilMethodBody Method = Body(new CilBuilder().Return());
    private static readonly CliTypeIdentity Open = CliTypeIdentity.GenericParameter(method: false, 0);

    private sealed class Declared(CliTypeIdentity? type) : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, Slot slot) => type;
    }

    private sealed class Relates(TypeRelationshipCharacteristics found) : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Assert.False(candidate.ContainsGenericParameters || target.ContainsGenericParameters);
            return new(found);
        }
    }

    private static bool Stands(CliTypeIdentity? slot, CliTypeIdentity field, TypeRelationshipCharacteristics found) =>
        new ReferenceSlotClassifier(new Declared(slot), new Relates(found)).Classify(Method, (false, 0), field);

    [Fact]
    public void ASlotOfTheFieldsTypeOrOneAlwaysAssignableToItStandsForTheField()
    {
        Assert.True(Stands(Pair, Pair, TypeRelationshipCharacteristics.None));
        Assert.True(Stands(Other, Pair, TypeRelationshipCharacteristics.Hierarchy));
        Assert.True(Stands(Other, Pair, TypeRelationshipCharacteristics.Hierarchy | TypeRelationshipCharacteristics.GenericVariance));
        Assert.False(Stands(Other, Pair, TypeRelationshipCharacteristics.None));
        // Assignable only where the array's element is.
        Assert.False(Stands(Other, Pair, TypeRelationshipCharacteristics.ElementChecked));
    }

    [Fact]
    public void AnOpenTypeStandsOnlyForItself()
    {
        Assert.False(Stands(Open, Pair, TypeRelationshipCharacteristics.Hierarchy));
        Assert.False(Stands(Pair, Array(Open), TypeRelationshipCharacteristics.Hierarchy));
        Assert.True(Stands(Array(Open), Array(Open), TypeRelationshipCharacteristics.None));
    }

    [Fact]
    public void ASlotOfNoKnownTypeOrOfAValueDoesNot()
    {
        Assert.False(Stands(null, Pair, TypeRelationshipCharacteristics.Hierarchy));
        Assert.False(Stands(Int32, Pair, TypeRelationshipCharacteristics.Hierarchy));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var classifier = new ReferenceSlotClassifier(new Declared(Pair), new Relates(TypeRelationshipCharacteristics.None));
        Assert.Throws<ArgumentNullException>(() => new ReferenceSlotClassifier(null!, new Relates(TypeRelationshipCharacteristics.None)));
        Assert.Throws<ArgumentNullException>(() => new ReferenceSlotClassifier(new Declared(Pair), null!));
        Assert.Throws<ArgumentNullException>(() => classifier.Classify(null!, (false, 0), Pair));
        Assert.Throws<ArgumentNullException>(() => classifier.Classify(Method, (false, 0), null!));
    }

    private static CliTypeIdentity Array(CliTypeIdentity element) => CliTypeIdentity.SzArray(element);
}
