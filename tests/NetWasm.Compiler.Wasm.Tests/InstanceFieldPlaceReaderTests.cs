// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

// The place in its struct of the instance field an ldfld, ldflda or stfld names, by the field's definition or its
// instance; a static field, which they may name too, and any other instruction have none, and a field access naming
// its field another way throws.
public sealed class InstanceFieldPlaceReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("Places");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly FieldDefinitionModel Second = new(new(Assembly, 0x04000002), Owner, "Second", Int, false);
    private static readonly FieldDefinitionModel Shared = new(new(Assembly, 0x04000003), Owner, "Shared", Int, true);

    // By its definition, the definition's layout and signature type; by its instance, the instance's layout and field
    // type: a generic struct's field lies where its instance puts it, with the instance's type.
    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.StoreField)]
    public void AnInstanceFieldHasThePlaceItsNamingGivesIt(CilOperation operation)
    {
        var reader = Reader();

        var byDefinition = reader.Read(Access(operation, new CilOperand.Entity(Second.Key)))!.Value;
        var byInstance = reader.Read(Access(operation, new CilOperand.FieldInstance(new(Second, Pair, Long))))!.Value;

        Assert.Equal((4, 4, Int), (byDefinition.Offset, byDefinition.Size, byDefinition.Type));
        Assert.Equal((16, 8, Long), (byInstance.Offset, byInstance.Size, byInstance.Type));
    }

    // Neither naming of a static field asks for a layout, which the stub has only for the instance field.
    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.StoreField)]
    public void AStaticFieldHasNoPlace(CilOperation operation)
    {
        var reader = Reader();

        Assert.Null(reader.Read(Access(operation, new CilOperand.Entity(Shared.Key))));
        Assert.Null(reader.Read(Access(operation, new CilOperand.FieldInstance(new(Shared, Pair, Int)))));
    }

    [Theory]
    [InlineData(CilOperation.LoadStaticField)]
    [InlineData(CilOperation.LoadStaticFieldAddress)]
    [InlineData(CilOperation.StoreStaticField)]
    [InlineData(CilOperation.LoadObject)]
    public void OtherInstructionsHaveNoPlace(CilOperation operation) =>
        Assert.Null(Reader().Read(Access(operation, new CilOperand.Entity(Second.Key))));

    [Fact]
    public void AFieldAccessNamingItsFieldAnotherWayThrows() =>
        Assert.Throws<InvalidOperationException>(() => Reader().Read(Access(CilOperation.LoadField, new CilOperand.Index(0))));

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldPlaceReader(null!, new Fields()));
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldPlaceReader(new Fields(), null!));
    }

    private static InstanceFieldPlaceReader Reader() => new(new Fields(), new Fields());

    private static CilInstruction Access(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    // Only the instance field has a layout: asking for the static field's fails the test.
    private sealed class Fields : IFieldRepository, IInstanceFieldLayoutProvider
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == Second.Key ? Second : Shared;

        public FieldLayout GetFieldLayout(FieldInstanceModel field) =>
            field.Definition == Second ? new(16) { Size = 8 } : throw new InvalidOperationException("A static field has no layout.");

        public FieldLayout GetFieldLayout(EntityKey field) =>
            field == Second.Key ? new(4) { Size = 4 } : throw new InvalidOperationException("A static field has no layout.");
    }
}
