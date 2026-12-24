// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class StaticFieldAccessClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Accesses");
    private static readonly FieldDefinitionModel Field = new(
        new EntityKey(Assembly, 0x04000001), new EntityKey(Assembly, 0x02000001), "s_value", CliValueKind.I4, true);
    private static readonly CilOperand Instance = new CilOperand.FieldInstance(new FieldInstanceModel(
        Field, CliTypeIdentity.Named(Assembly, "", "Owner", false), CliTypeIdentity.Primitive("i4", CliValueKind.I4)));

    // A static field's load, store or address is an access when it names the field, by instance or by definition.
    [Theory]
    [InlineData(CilOperation.LoadStaticField)]
    [InlineData(CilOperation.StoreStaticField)]
    [InlineData(CilOperation.LoadStaticFieldAddress)]
    public void EachStaticFieldOperationNamingItsFieldIsAnAccess(CilOperation operation)
    {
        var classifier = new StaticFieldAccessClassifier();

        Assert.True(classifier.Classify(new(0, 1, operation, Instance)));
        Assert.True(classifier.Classify(new(0, 1, operation, new CilOperand.Entity(Field.Key))));
        Assert.False(classifier.Classify(new(0, 1, operation, new CilOperand.Index(0))));
    }

    // An instance field's load names a field but checks no type's initialization.
    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    public void AnInstanceFieldOperationIsNotAnAccess(CilOperation operation) =>
        Assert.False(new StaticFieldAccessClassifier().Classify(new(0, 1, operation, Instance)));

    [Fact]
    public void RejectsAMissingInstruction() =>
        Assert.Throws<ArgumentNullException>(() => new StaticFieldAccessClassifier().Classify(null!));
}
