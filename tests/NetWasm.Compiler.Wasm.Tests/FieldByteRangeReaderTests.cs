// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The bytes an ldfld, stfld or ldflda names within its struct, by the field's instance or token; a static field, which
// they may name too (the object is then evaluated and dropped), names none.
public sealed class FieldByteRangeReaderTests
{
    private static readonly EntityKey Instance = Key(0x04000001);
    private static readonly EntityKey Static = Key(0x04000002);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Holder", isValueType: true);

    [Fact]
    public void RejectsAMissingInstruction() =>
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));

    [Fact]
    public void AnInstanceFieldByTokenNamesItsBytes() =>
        Assert.Equal((8, 4), Reader().Read(I(0, CilOperation.LoadField, new CilOperand.Entity(Instance))));

    // The instance's layout, not the definition's: a generic struct's field lies where its instance puts it.
    [Fact]
    public void AnInstanceFieldByInstanceNamesItsInstancesBytes() =>
        Assert.Equal((16, 2), Reader().Read(I(0, CilOperation.StoreField, ByInstance(Instance, isStatic: false))));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaticFieldNamesNoBytes(bool byInstance) =>
        Assert.Null(Reader().Read(I(0, CilOperation.LoadFieldAddress,
            byInstance ? ByInstance(Static, isStatic: true) : new CilOperand.Entity(Static))));

    private static CilOperand.FieldInstance ByInstance(EntityKey key, bool isStatic) => new(
        new(new(key, TypeKey, "F", CliValueKind.I8, IsStatic: isStatic), Holder, CliTypeIdentity.Primitive("i8", CliValueKind.I8)));

    private static FieldByteRangeReader Reader() => new(new Fields(), new Layouts());

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new(key, TypeKey, "F", CliValueKind.I8, IsStatic: key == Static);
    }

    // Only the instance field has a layout: asking for a static field's fails the test.
    private sealed class Layouts : IInstanceFieldLayoutProvider
    {
        public FieldLayout GetFieldLayout(FieldInstanceModel field) =>
            field.Definition.Key == Instance ? new(16) { Size = 2 } : throw new InvalidOperationException("A static field has no layout.");

        public FieldLayout GetFieldLayout(EntityKey field) =>
            field == Instance ? new(8) { Size = 4 } : throw new InvalidOperationException("A static field has no layout.");
    }
}
