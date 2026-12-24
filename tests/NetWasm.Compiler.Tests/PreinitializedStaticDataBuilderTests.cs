// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

// Each preinitialized value is written at its field's static address in the field's width, little-endian, as stsfld
// stores it; a string literal is its laid-out object's address at the reference width; a zero writes nothing, as
// static data starts zeroed. Every initializer it went through is recorded for the emission to drop.
public sealed class PreinitializedStaticDataBuilderTests
{
    private static readonly AssemblyIdentity Fixture = new("Preinitialization");
    private static readonly AssemblyIdentity Earlier = new("Another");
    private static readonly EntityKey Owner = new(Fixture, 0x02000001);
    private static readonly EntityKey Initializer = new(Fixture, 0x06000001);
    private static readonly EntityKey Field = new(Fixture, 0x04000001);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "String", false);

    public static TheoryData<string, CliValueKind, long, double, byte[]> Widths => new()
    {
        { "bool", CliValueKind.I4, 1, 0, [1] },
        { "u1", CliValueKind.I4, 300, 0, [44] },
        { "i1", CliValueKind.I4, -1, 0, [0xFF] },
        { "char", CliValueKind.I4, 'Q', 0, [0x51, 0] },
        { "u2", CliValueKind.I4, 65000, 0, [0xE8, 0xFD] },
        { "i2", CliValueKind.I4, -1234, 0, [0x2E, 0xFB] },
        { "i4", CliValueKind.I4, 100000, 0, [0xA0, 0x86, 0x01, 0] },
        { "u4", CliValueKind.I4, unchecked((int)0xF0F0F0F0), 0, [0xF0, 0xF0, 0xF0, 0xF0] },
        { "i8", CliValueKind.I8, long.MinValue + 3, 0, [3, 0, 0, 0, 0, 0, 0, 0x80] },
        { "u8", CliValueKind.I8, 4000000000, 0, [0x00, 0x28, 0x6B, 0xEE, 0, 0, 0, 0] },
        { "f4", CliValueKind.F8, 0, 0.5, [0, 0, 0, 0x3F] },
        { "f4", CliValueKind.F8, 0, -0.0, [0, 0, 0, 0x80] },
        { "f8", CliValueKind.F8, 0, -0.0, [0, 0, 0, 0, 0, 0, 0, 0x80] },
        { "f8", CliValueKind.F8, 0, 0.5, [0, 0, 0, 0, 0, 0, 0xE0, 0x3F] },
    };

    [Theory]
    [MemberData(nameof(Widths))]
    public void AValueIsWrittenAtItsFieldsWidth(string primitive, CliValueKind kind, long whole, double real, byte[] expected)
    {
        var storage = CliTypeIdentity.Primitive(primitive, kind == CliValueKind.F8 ? (primitive == "f4" ? CliValueKind.F4 : CliValueKind.F8) : kind);
        var setup = Setup(WasmTargetLayout.Wasm32, storage, expected.Length, new(kind, whole, real));

        setup.Builder.Build();

        var segment = Assert.Single(setup.State.Segments);
        Assert.Equal(200, segment.Address);
        Assert.Equal(expected, segment.Data.ToArray());
        Assert.Equal([Initializer], setup.State.PreinitializedInitializers);
    }

    [Fact]
    public void ANaNKeepsItsBits()
    {
        var f8 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
        var setup = Setup(WasmTargetLayout.Wasm32, f8, 8, new(CliValueKind.F8, 0, double.NaN));

        setup.Builder.Build();

        Assert.Equal(BitConverter.GetBytes(BitConverter.DoubleToInt64Bits(double.NaN)), Assert.Single(setup.State.Segments).Data.ToArray());
    }

    [Theory]
    [InlineData("i4", CliValueKind.I4)]
    [InlineData("f8", CliValueKind.F8)]
    public void AZeroWritesNothingButTheInitializerIsStillPreinitialized(string primitive, CliValueKind kind)
    {
        var storage = CliTypeIdentity.Primitive(primitive, kind);
        var setup = Setup(WasmTargetLayout.Wasm32, storage, primitive == "i4" ? 4 : 8, new(kind, 0, 0));

        setup.Builder.Build();

        Assert.Empty(setup.State.Segments);
        Assert.Equal([Initializer], setup.State.PreinitializedInitializers);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public void AStringLiteralIsItsObjectsAddressAtTheReferenceWidth(bool wasm64, int width)
    {
        var target = wasm64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32;
        var setup = Setup(target, Text, width, new(CliValueKind.ManagedReference, 0, 0, "Hello"));
        setup.State.Strings.Add("Hello", new StringLayout(0x01020304, 5, 8));

        setup.Builder.Build();

        var expected = new byte[width];
        expected[0] = 4; expected[1] = 3; expected[2] = 2; expected[3] = 1;
        Assert.Equal(expected, Assert.Single(setup.State.Segments).Data.ToArray());
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public void ANullReferenceWritesNothing(bool wasm64, int width)
    {
        var setup = Setup(wasm64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32, Text, width,
            new(CliValueKind.ManagedReference, 0, 0));

        setup.Builder.Build();

        Assert.Empty(setup.State.Segments);
        Assert.Equal([Initializer], setup.State.PreinitializedInitializers);
    }

    // A field no instruction names has no storage and nothing reads it.
    [Fact]
    public void AFieldTheProgramDoesNotNameIsSkipped()
    {
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var setup = Setup(WasmTargetLayout.Wasm32, i4, 4, new(CliValueKind.I4, 7, 0), named: false, laidOut: false);

        setup.Builder.Build();

        Assert.Empty(setup.State.Segments);
        Assert.Equal([Initializer], setup.State.PreinitializedInitializers);
    }

    // Two owners write in assembly name order, then token order, whatever order the program lists them in.
    [Fact]
    public void OwnersWriteInAssemblyThenTokenOrder()
    {
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var otherInitializer = new EntityKey(Earlier, 0x06000009);
        var otherField = new EntityKey(Earlier, 0x04000009);
        var fields = new Fields(
            new(Field, Owner, "value", i4, true) { IsInitOnly = true },
            new(otherField, new(Earlier, 0x02000009), "other", i4, true) { IsInitOnly = true });
        var program = Program([Field, otherField]) with
        {
            PreinitializedTypes = ImmutableDictionary<EntityKey, PreinitializedType>.Empty
                .Add(Initializer, new(Owner, [new(Field, i4, new(CliValueKind.I4, 1, 0))]))
                .Add(otherInitializer, new(new(Earlier, 0x02000009), [new(otherField, i4, new(CliValueKind.I4, 2, 0))])),
        };
        var types = Types(WasmTargetLayout.Wasm32, i4, 4);
        var state = new ManagedStaticDataBuildState();
        state.StaticFields.Add(Field, new(200));
        state.StaticFields.Add(otherField, new(300));

        new PreinitializedStaticDataBuilder(fields, program, types, state).Build();

        Assert.Equal([300, 200], state.Segments.Select(static segment => segment.Address).ToArray());
        Assert.Equal(new HashSet<EntityKey> { Initializer, otherInitializer }, state.PreinitializedInitializers);
    }

    [Fact]
    public void ANamedFieldWithoutStaticStorageFails()
    {
        var setup = Setup(WasmTargetLayout.Wasm32, CliTypeIdentity.Primitive("i4", CliValueKind.I4), 4,
            new(CliValueKind.I4, 7, 0), laidOut: false);

        AssertContract(setup.Builder, "has no static storage");
        Assert.Empty(setup.State.PreinitializedInitializers);
    }

    [Fact]
    public void AFieldTypeWithoutAValueLayoutFails()
    {
        var setup = Setup(WasmTargetLayout.Wasm32, CliTypeIdentity.Primitive("i4", CliValueKind.I4), null,
            new(CliValueKind.I4, 7, 0));

        AssertContract(setup.Builder, "was not generated");
    }

    [Fact]
    public void AValueWhoseWidthDiffersFromItsFieldsFails()
    {
        var setup = Setup(WasmTargetLayout.Wasm32, CliTypeIdentity.Primitive("i4", CliValueKind.I4), 2,
            new(CliValueKind.I4, 7, 0));

        AssertContract(setup.Builder, "holds 2 bytes, not 4");
    }

    [Fact]
    public void ALiteralThatWasNotLaidOutFails()
    {
        var setup = Setup(WasmTargetLayout.Wasm32, Text, 4, new(CliValueKind.ManagedReference, 0, 0, "Missing"));

        AssertContract(setup.Builder, "literal that was not laid out");
    }

    [Fact]
    public void AStorageWithoutAStaticDataFormFails()
    {
        var setup = Setup(WasmTargetLayout.Wasm32, CliTypeIdentity.Primitive("nint", CliValueKind.NativeInt), 4,
            new(CliValueKind.NativeInt, 5, 0));

        AssertContract(setup.Builder, "has no static data form");
    }

    [Fact]
    public void TheEmptyBuilderWritesNothing() => EmptyPreinitializedStaticDataBuilder.Instance.Build();

    private static void AssertContract(PreinitializedStaticDataBuilder builder, string message)
    {
        var failure = Assert.Throws<CompilerException>(builder.Build);
        Assert.Equal(DiagnosticCode.RuntimeContract, failure.Diagnostic.Code);
        Assert.Contains(message, failure.Message, StringComparison.Ordinal);
    }

    private static (PreinitializedStaticDataBuilder Builder, ManagedStaticDataBuildState State) Setup(
        WasmTargetLayout target, CliTypeIdentity storage, int? size, StoredConstant value, bool named = true, bool laidOut = true)
    {
        var fields = new Fields(new FieldDefinitionModel(Field, Owner, "value", storage, true) { IsInitOnly = true });
        var program = Program(named ? [Field] : []) with
        {
            PreinitializedTypes = ImmutableDictionary<EntityKey, PreinitializedType>.Empty
                .Add(Initializer, new(Owner, [new(Field, storage, value)])),
        };
        var state = new ManagedStaticDataBuildState();
        if (laidOut) state.StaticFields.Add(Field, new(200));
        return (new PreinitializedStaticDataBuilder(fields, program, Types(target, storage, size), state), state);
    }

    private static ManagedTypeLayouts Types(WasmTargetLayout target, CliTypeIdentity storage, int? size)
    {
        var values = new ManagedValueLayoutState();
        if (size is { } bytes) values.Values.Add(storage, new ValueLayout(storage, bytes, bytes, []));
        return new ManagedTypeLayouts(
            ImmutableDictionary<EntityKey, ObjectLayout>.Empty,
            ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty,
            ImmutableDictionary<string, ObjectLayout>.Empty,
            ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty,
            values,
            target,
            -1,
            -1,
            -1,
            -1);
    }

    private static ReachableProgram Program(EntityKey[] fields) => new(
        null,
        ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(),
        [Owner],
        ProgramCollections.SetOf(fields),
        [Initializer],
        [],
        [],
        [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
        ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty,
        []);

    private sealed class Fields(params FieldDefinitionModel[] fields) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => fields.Single(field => field.Key == key);
    }
}
