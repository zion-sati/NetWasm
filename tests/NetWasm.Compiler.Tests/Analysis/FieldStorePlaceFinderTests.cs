// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.FieldStoreFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// Inner { V }, Outer { I } of Inner, both structs, and the class Node { X, I, static S }; locals 0 and 2 and argument 0 hold
// an Inner, where a store takes their address.
public sealed class FieldStorePlaceFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly EntityKey Inner = new(Assembly, 0x02000001), Outer = new(Assembly, 0x02000002), Node = new(Assembly, 0x02000003);
    private static readonly CilOperand.Entity InnerV = Field(1), OuterI = Field(2), NodeX = Field(3), NodeI = Field(4), NodeS = Field(5);

    private static CilOperand.Entity Field(int token) => new CilOperand.Entity(new(Assembly, 0x04000000 + token));

    [Theory]
    [InlineData("node.X = 1", "named")]
    [InlineData("node.I.V = 1", "named")]
    [InlineData("local.V = 1", "named")]
    [InlineData("argument.V = 1", "named")]
    [InlineData("static.V = 1", "named")]
    [InlineData("elements[0].V = 1", "named")]
    [InlineData("grid[0, 0].V = 1", "named")]
    [InlineData("node.X seen as an Inner, V = 1", "unknown")]
    [InlineData("local Outer seen as an Inner, V = 1", "unknown")]
    [InlineData("an element seen as an Inner, V = 1", "unknown")]
    [InlineData("outer.I seen as an Outer, I.V = 1", "unknown")]
    [InlineData("a field no type declares, of an element = 1", "unknown")]
    [InlineData("reference.V, a field of the instance = 1", "argument 0, Inner")]
    [InlineData("local.V, a field of the instance = 1", "named")]
    [InlineData("reference.V = 1", "argument 0, Inner")]
    [InlineData("outer.I.V = 1", "argument 0, Outer")]
    [InlineData("local reference.V = 1", "local 1, Inner")]
    [InlineData("reference.V = other = 1", "argument 0, Inner")]
    [InlineData("reference = other before the store", "unknown")]
    [InlineData("reference = other after the store", "argument 0, Inner")]
    [InlineData("other reference stored before the store", "argument 0, Inner")]
    [InlineData("Get().V = 1", "unknown")]
    [InlineData("Get().I.V = 1", "unknown")]
    [InlineData("(c ? ref a : ref b).V = 1", "unknown")]
    public void AStoresPlaceIsWhereItsAddressComesFrom(string store, string expected)
    {
        (CilOperation, CilOperand) none = (CilOperation.Nop, new CilOperand.None()), one = (CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
        var argument = Slot(CilOperation.LoadArgument, 0);
        (CilOperation, CilOperand) v = (CilOperation.StoreField, InnerV), get = (CilOperation.LoadNull, new CilOperand.None());
        (CilOperation, CilOperand)[] code = store switch
        {
            "node.X = 1" => [argument, one, (CilOperation.StoreField, NodeX)],
            "node.I.V = 1" => [argument, (CilOperation.LoadFieldAddress, NodeI), one, v],
            "local.V = 1" => [Slot(CilOperation.LoadLocalAddress, 0), one, v],
            "argument.V = 1" => [Slot(CilOperation.LoadArgumentAddress, 0), one, v],
            "static.V = 1" => [(CilOperation.LoadStaticFieldAddress, NodeS), one, v],
            "elements[0].V = 1" => [argument, one, (CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Type(Inner))), one, v],
            "grid[0, 0].V = 1" =>
                [argument, one, one, (CilOperation.LoadRectangularArrayElementAddress, new CilOperand.TypeIdentity(CliTypeIdentity.Array(Type(Inner), 2))), one, v],
            "node.X seen as an Inner, V = 1" => [argument, (CilOperation.LoadFieldAddress, NodeX), one, v],
            "local Outer seen as an Inner, V = 1" => [Slot(CilOperation.LoadLocalAddress, 1), one, v],
            "an element seen as an Inner, V = 1" =>
                [argument, one, (CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Type(Outer))), one, v],
            "outer.I seen as an Outer, I.V = 1" =>
                [argument, (CilOperation.LoadFieldAddress, OuterI), (CilOperation.LoadFieldAddress, OuterI), one, v],
            "a field no type declares, of an element = 1" =>
                [argument, one, (CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Type(Inner))), one,
                    (CilOperation.StoreField, new CilOperand.None())],
            "reference.V, a field of the instance = 1" => [argument, one, (CilOperation.StoreField, InstanceV)],
            "local.V, a field of the instance = 1" => [Slot(CilOperation.LoadLocalAddress, 0), one, (CilOperation.StoreField, InstanceV)],
            "reference.V = 1" => [argument, one, v],
            "outer.I.V = 1" => [argument, (CilOperation.LoadFieldAddress, OuterI), one, v],
            "local reference.V = 1" => [Slot(CilOperation.LoadLocal, 1), one, v],
            "reference.V = other = 1" => [argument, (CilOperation.Duplicate, new CilOperand.None()), (CilOperation.Pop, new CilOperand.None()), one, v],
            "reference = other before the store" => [argument, argument, Slot(CilOperation.StoreArgument, 0), one, v],
            "reference = other after the store" => [argument, one, v, argument, Slot(CilOperation.StoreArgument, 0)],
            "other reference stored before the store" => [argument, argument, Slot(CilOperation.StoreLocal, 0), one, v],
            "Get().V = 1" => [get, one, v],
            "Get().I.V = 1" => [get, (CilOperation.LoadFieldAddress, OuterI), one, v],
            _ => [argument, (CilOperation.Branch, new CilOperand.BranchTarget(2)), one, v],
        };
        var body = Body([none, .. code]);

        var (index, place) = Assert.Single(Finder().Find(body));

        Assert.Equal(CilOperation.StoreField, body.Instructions[index].Operation);
        Assert.Equal(expected, place switch
        {
            { IsNamed: true } => "named",
            { Through: { } owner } => $"{(owner.Slot.IsArgument ? "argument" : "local")} {owner.Slot.Index}, {(owner.Type == Inner ? "Inner" : "Outer")}",
            _ => "unknown",
        });
    }

    // A slot's address that something other than a field access takes says nothing of a later store.
    [Fact]
    public void AnAddressTakenElsewhereIsNoPlace()
    {
        var body = Body([Slot(CilOperation.LoadLocalAddress, 0), (CilOperation.Pop, new CilOperand.None()),
            (CilOperation.LoadNull, new CilOperand.None()), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.StoreField, InnerV)]);

        Assert.Equal(FieldStorePlace.Unknown, Assert.Single(Finder().Find(body)).Value);
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));

    private static FieldStorePlaceFinder Finder() => Places(new Program(), new Program());

    private static readonly CilOperand InstanceV =
        new CilOperand.FieldInstance(new(new Program().GetField(new(Assembly, 0x04000001)), Type(Inner), CliTypeIdentity.FromStackKind(CliValueKind.I4)));

    private static (CilOperation, CilOperand) Slot(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    private static CliTypeIdentity Type(EntityKey key) => CliTypeIdentity.FromDefinition(new Program().GetTypeDefinition(key));

    private static CilMethodBody Body((CilOperation Operation, CilOperand Operand)[] code) => new(
        new MethodDefinitionModel(new(Assembly, 0x06000001), Node, "Probe", true,
            MethodSignatureModel.Create(CliValueKind.Void) with { ParameterSignatureTypes = [Type(Inner)] }, 0),
        4, [], [.. code.Append((CilOperation.Return, new CilOperand.None())).Select(static (instruction, offset) =>
            new CilInstruction(offset, offset + 1, instruction.Item1, instruction.Item2))])
    {
        LocalSignatureTypes = [Type(Inner), Type(Outer), Type(Inner)],
    };

    private sealed class Program : ITypeRepository, IFieldRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", key == Inner ? "Inner" : key == Outer ? "Outer" : "Node", key != Node, [], []);

        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, (key.MetadataToken & 0xff) switch { 1 => Inner, 2 => Outer, _ => Node }, "F", CliValueKind.I4, key == NodeS.Key)
            {
                SignatureType = (key.MetadataToken & 0xff) is 2 or 4 or 5 ? Type(Inner) : CliTypeIdentity.FromStackKind(CliValueKind.I4),
            };
    }
}
