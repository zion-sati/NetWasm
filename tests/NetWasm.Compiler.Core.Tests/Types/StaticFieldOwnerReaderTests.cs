// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class StaticFieldOwnerReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("Owners");
    private static readonly EntityKey Type = new(Assembly, 0x02000001);
    private static readonly FieldDefinitionModel Field = new(new EntityKey(Assembly, 0x04000001), Type, "s_value", CliValueKind.I4, true);
    private static readonly CliTypeIdentity OfInt = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "", "Owner`1", false), [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);

    // A field instance names the field's declaring type and that type's instantiation.
    [Fact]
    public void AFieldInstanceNamesItsDeclaringTypeAndInstantiation()
    {
        var access = new CilInstruction(0, 1, CilOperation.LoadStaticField, new CilOperand.FieldInstance(
            new FieldInstanceModel(Field, OfInt, CliTypeIdentity.Primitive("i4", CliValueKind.I4))));

        Assert.Equal(new StaticFieldOwner(Type, OfInt), new StaticFieldOwnerReader(new Fields()).Read(access));
    }

    // A field definition, read from the field repository, names only its declaring type.
    [Fact]
    public void AFieldDefinitionNamesOnlyItsDeclaringType()
    {
        var access = new CilInstruction(0, 1, CilOperation.StoreStaticField, new CilOperand.Entity(Field.Key));

        Assert.Equal(new StaticFieldOwner(Type, null), new StaticFieldOwnerReader(new Fields()).Read(access));
    }

    // An instruction that names no field is not an access: reading its owner fails loudly.
    [Fact]
    public void AnInstructionNamingNoFieldHasNoOwner()
    {
        var access = new CilInstruction(0, 1, CilOperation.LoadStaticField, new CilOperand.Index(0));

        Assert.Equal("access", Assert.Throws<ArgumentException>(() => new StaticFieldOwnerReader(new Fields()).Read(access)).ParamName);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Equal("fields", Assert.Throws<ArgumentNullException>(() => new StaticFieldOwnerReader(null!)).ParamName);
        Assert.Throws<ArgumentNullException>(() => new StaticFieldOwnerReader(new Fields()).Read(null!));
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == Field.Key ? Field : throw new KeyNotFoundException();
    }
}
