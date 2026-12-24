// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A static readonly field's load becomes the constant its owner's static constructor stores in it, as its type reads it
// back; where the constructor does more, the load keeps the owner's initialization as an address it drops. A field the
// constructor does not store holds zero where the constructor does nothing else or only ever stores zero in it.
public sealed class ConstantStaticFieldRewriterTests
{
    private static readonly AssemblyIdentity Fixture = new("ConstantStaticFields");
    private static readonly EntityKey OwnerKey = new(Fixture, 0x02000001);
    private static readonly EntityKey ShapeKey = new(Fixture, 0x02000002);
    private static readonly EntityKey ModeKey = new(Fixture, 0x02000003);
    private static readonly EntityKey Field = new(Fixture, 0x04000001);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Fixture, "Fixture", "Owner", false);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Fixture, "Fixture", "Shape", true);
    private static readonly CliTypeIdentity Mode = CliTypeIdentity.Named(Fixture, "Fixture", "Mode", true);
    private static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void AStoredConstantReplacesTheLoadWhereTheConstructorDoesNothingElse()
    {
        var stores = new Stores(Stored(new(CliValueKind.I4, 42, 0)), complete: true);

        var rewritten = Rewriter(ReadOnlyField(I4), stores).Rewrite(Body(Load(), I(CilOperation.Return)));

        Assert.Equal([(CilOperation.LoadInt32, (CilOperand)new CilOperand.ConstantI4(42)), (CilOperation.Return, new CilOperand.None())],
            rewritten.Instructions.Select(instruction => (instruction.Operation, instruction.Operand)));
        Assert.Equal([0, 1], rewritten.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal(OwnerKey, Assert.Single(stores.Owners));
    }

    // The constructor still runs, and fails, where .NET's would: its owner's initialization stays as an address dropped.
    [Fact]
    public void AStoredConstantKeepsTheInitializationWhereTheConstructorDoesMore()
    {
        var rewritten = Rewriter(ReadOnlyField(I4), new Stores(Stored(new(CliValueKind.I4, 42, 0)), complete: false))
            .Rewrite(Body(Load(), I(CilOperation.Return)));

        Assert.Equal(
            [CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Entity(Field), rewritten.Instructions[0].Operand);
        Assert.Equal(new CilOperand.ConstantI4(42), rewritten.Instructions[2].Operand);
    }

    // A literal is the object its store stored, so the load reads it, with or without the initialization.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStringFieldReadsItsLiteral(bool complete)
    {
        var rewritten = Rewriter(ReadOnlyField(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)),
            new Stores(Stored(new(CliValueKind.ManagedReference, 0, 0, "Hello")), complete)).Rewrite(Body(Load(), I(CilOperation.Return)));

        Assert.Equal(
            complete
                ? [CilOperation.LoadString, CilOperation.Return]
                : [CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.LoadString, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.UserString("Hello"), rewritten.Instructions[^2].Operand);
    }

    // Valid IL never stores a literal in a field of a value type; were one there, its load stays.
    [Fact]
    public void ALiteralInAFieldOfAValueTypeLeavesTheLoad()
    {
        var body = Body(Load(), I(CilOperation.Return));

        Assert.Same(body, Rewriter(ReadOnlyField(I4),
            new Stores(Stored(new(CliValueKind.ManagedReference, 0, 0, "Hello")), complete: true)).Rewrite(body));
    }

    [Fact]
    public void AnUnstoredFieldReadsZeroWhereTheConstructorDoesNothingElse()
    {
        var rewritten = Rewriter(ReadOnlyField(I4), new Stores(Stored(), complete: true)).Rewrite(Body(Load(), I(CilOperation.Return)));

        Assert.Equal(new CilOperand.ConstantI4(0), rewritten.Instructions[0].Operand);
        Assert.Equal(2, rewritten.Instructions.Length);
    }

    [Fact]
    public void AFieldOnlyEverStoredZeroReadsZeroAndKeepsTheInitialization()
    {
        var rewritten = Rewriter(ReadOnlyField(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)),
            new Stores(Stored(), complete: false, zero: [Field])).Rewrite(Body(Load(), I(CilOperation.Return)));

        Assert.Equal(
            [CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.LoadNull, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void AnUnstoredFieldTheConstructorMayWriteStays()
    {
        var body = Body(Load(), I(CilOperation.Return));

        Assert.Same(body, Rewriter(ReadOnlyField(I4), new Stores(Stored(), complete: false)).Rewrite(body));
    }

    // A field whose type holds no constant, as a struct, stays: its owner's stores are not even read.
    [Fact]
    public void AStructFieldStays()
    {
        var stores = new Stores(Stored(), complete: true);
        var body = Body(Load(), I(CilOperation.Return));

        Assert.Same(body, Rewriter(ReadOnlyField(Shape), stores).Rewrite(body));
        Assert.Empty(stores.Owners);
    }

    // An enum field reads the constant as its underlying width stores it.
    [Fact]
    public void AnEnumFieldReadsTheConstantAtItsUnderlyingWidth()
    {
        var rewritten = Rewriter(ReadOnlyField(Mode), new Stores(Stored(new(CliValueKind.I4, 300, 0)), complete: true))
            .Rewrite(Body(Load(), I(CilOperation.Return)));

        Assert.Equal(new CilOperand.ConstantI4(44), rewritten.Instructions[0].Operand);
    }

    // A constant of a kind the field cannot hold has no load, and the field's load stays.
    [Fact]
    public void AConstantTheFieldCannotHoldLeavesTheLoad()
    {
        var body = Body(Load(), I(CilOperation.Return));

        Assert.Same(body, Rewriter(ReadOnlyField(I4), new Stores(Stored(new(CliValueKind.F8, 0, 1.5)), complete: true)).Rewrite(body));
    }

    [Theory]
    [InlineData("instance")]
    [InlineData("writable")]
    [InlineData("literal")]
    [InlineData("initial data")]
    public void OnlyAStaticReadOnlyFieldWithoutDataIsRewritten(string shape)
    {
        var field = ReadOnlyField(I4);
        field = shape switch
        {
            "instance" => new FieldDefinitionModel(Field, OwnerKey, "value", I4, false) { IsInitOnly = true },
            "writable" => field with { IsInitOnly = false },
            "literal" => field with { IsLiteral = true },
            _ => field with { InitialData = [1, 0, 0, 0] },
        };
        var body = Body(Load(), I(CilOperation.Return));

        Assert.Same(body, Rewriter(field, new Stores(Stored(new(CliValueKind.I4, 42, 0)), complete: true)).Rewrite(body));
    }

    // A volatile load keeps its memory semantics.
    [Fact]
    public void AVolatileLoadStays()
    {
        var body = Body(I(CilOperation.Volatile), Load(), I(CilOperation.Return));

        Assert.Same(body, Rewriter(ReadOnlyField(I4), new Stores(Stored(new(CliValueKind.I4, 42, 0)), complete: true)).Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutAStaticLoadIsReturnedAsItIs()
    {
        var body = Body(I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.Return));

        Assert.Same(body, Rewriter(ReadOnlyField(I4), new Stores(Stored(), complete: true)).Rewrite(body));
    }

    // Instructions around a folded load keep their order and are renumbered past what it became.
    [Fact]
    public void TheRestOfTheBodyIsKeptAndRenumbered()
    {
        var rewritten = Rewriter(ReadOnlyField(I4), new Stores(Stored(new(CliValueKind.I4, 7, 0)), complete: false)).Rewrite(
            Body(I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Load(), I(CilOperation.Add), I(CilOperation.Return)));

        Assert.Equal(
            [CilOperation.LoadInt32, CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Add,
             CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([0, 1, 2, 3, 4, 5], rewritten.Instructions.Select(instruction => instruction.Offset));
    }

    [Fact]
    public void ANullBodyIsRefused() =>
        Assert.Throws<ArgumentNullException>(() => Rewriter(ReadOnlyField(I4), new Stores(Stored(), complete: true)).Rewrite(null!));

    private static ConstantStaticFieldRewriter Rewriter(FieldDefinitionModel field, Stores stores)
    {
        var facts = new Facts(field);
        return new(facts, facts, facts, stores, new ConstantFieldStorageReader(facts));
    }

    private static FieldDefinitionModel ReadOnlyField(CliTypeIdentity type) =>
        new(Field, OwnerKey, "value", type, true) { IsInitOnly = true };

    private static Dictionary<EntityKey, StoredConstant> Stored(StoredConstant? value = null) =>
        value is { } stored ? new() { [Field] = stored } : [];

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(new MethodDefinitionModel(new(Fixture, 0x06000001), OwnerKey, "Read", true, MethodSignatureModel.Create(CliValueKind.I4), 1),
            8, [], [.. instructions.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);

    private static CilInstruction Load() => I(CilOperation.LoadStaticField, new CilOperand.Entity(Field));

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None());

    private sealed class Stores(Dictionary<EntityKey, StoredConstant> constants, bool complete, EntityKey[]? zero = null)
        : IStaticConstructorStoreReader
    {
        public List<EntityKey> Owners { get; } = [];

        public StaticConstructorStores Read(TypeDefinitionModel owner)
        {
            Owners.Add(owner.Key);
            return new(constants, new HashSet<EntityKey>(zero ?? []), complete);
        }
    }

    private sealed class Facts(FieldDefinitionModel field) : IFieldRepository, ITypeIdentityResolver, ITypeDefinitionResolver
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == Field ? field : throw new KeyNotFoundException(key.ToString());

        public CliTypeIdentity GetTypeIdentity(EntityKey type) =>
            type == OwnerKey ? Owner : throw new KeyNotFoundException(type.ToString());

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => identity.FullName switch
        {
            "Fixture.Owner" => new(OwnerKey, "Fixture", "Owner", false, [Field], []),
            "Fixture.Shape" => new(ShapeKey, "Fixture", "Shape", true, [], []),
            "Fixture.Mode" => new(ModeKey, "Fixture", "Mode", true, [], [])
            {
                IsEnum = true,
                EnumUnderlyingType = CliTypeIdentity.Primitive("u1", CliValueKind.I4),
            },
            _ => throw new KeyNotFoundException(identity.FullName),
        };
    }
}
