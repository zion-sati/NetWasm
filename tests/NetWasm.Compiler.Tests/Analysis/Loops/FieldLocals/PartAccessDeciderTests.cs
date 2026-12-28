// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

public sealed class PartAccessDeciderTests
{
    private static readonly CliTypeIdentity BuilderType = ((CilOperand.TypeIdentity)StructType).Value;
    private static readonly CliTypeIdentity SegmentType = Fields.GetField(CilOperands.FieldKey(Segment)).SignatureType;
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt32 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity SByte = CliTypeIdentity.Primitive("i1", CliValueKind.I4);
    private static readonly CliTypeIdentity Char = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AnAccessStaysWithinAPartOfItsOwnType(string shape)
    {
        var (operation, operand, part, expected) = Cases[shape];

        Assert.Equal(expected, Decider().StaysWithin(new(0, 1, operation, operand), 0, part));
    }

    [Fact]
    public void ACallNobodyKnowsReachesPastThePart() => Assert.False(Decider().StaysWithin(new(0, 1, CilOperation.Call, Count), 0, BuilderType));

    [Fact]
    public void ACallWhoseArgumentHasNoKnownTypeReachesPastThePart()
    {
        var decider = new PartAccessDecider(new AccessedFieldReader(Fields), Fields, new Calls(), new Untyped());

        Assert.False(decider.StaysWithin(new(0, 1, CilOperation.Call, Taking(BuilderType)), 0, BuilderType));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (fields, calls, types) = (new AccessedFieldReader(Fields), new Calls(), new ArgumentTypeReader());

        Assert.Throws<ArgumentNullException>(() => new PartAccessDecider(null!, Fields, calls, types));
        Assert.Throws<ArgumentNullException>(() => new PartAccessDecider(fields, null!, calls, types));
        Assert.Throws<ArgumentNullException>(() => new PartAccessDecider(fields, Fields, null!, types));
        Assert.Throws<ArgumentNullException>(() => new PartAccessDecider(fields, Fields, calls, null!));
        Assert.Throws<ArgumentNullException>(() => Decider().StaysWithin(null!, 0, BuilderType));
        Assert.Throws<ArgumentNullException>(() => Decider().StaysWithin(new(0, 1, CilOperation.Pop, new CilOperand.None()), 0, null!));
    }

    private sealed class Untyped : IArgumentTypeReader
    {
        public CliTypeIdentity? Read(MethodInstanceModel method, int argument) => null;
    }

    private static PartAccessDecider Decider() => new(new AccessedFieldReader(Fields), Fields, new Calls(), new ArgumentTypeReader());

    private static CilOperand.TypeIdentity Type(CliTypeIdentity type) => new(type);

    private static CilOperand.MethodInstance Taking(CliTypeIdentity? addressed) => new(Method(7) with
    {
        Signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            addressed is null ? CliTypeIdentity.FromStackKind(CliValueKind.NativeInt) : CliTypeIdentity.ManagedByReference(addressed)),
    });

    private static readonly CilOperand.MethodInstance Receiver = new(FieldLocalsKit.Taking(8, Basket));

    private static CilOperand.FieldInstance Instance(CliTypeIdentity declaring) =>
        new(new(Fields.GetField(CilOperands.FieldKey(Count)), declaring, Int32));

    private static readonly Dictionary<string, (CilOperation Operation, CilOperand Operand, CliTypeIdentity Part, bool Expected)> Cases = new()
    {
        ["a field of the part"] = (CilOperation.LoadField, Count, BuilderType, true),
        ["a field of a modified part"] = (CilOperation.LoadField, Count, CliTypeIdentity.Modified(BuilderType, SegmentType, true), true),
        ["a field of another type"] = (CilOperation.StoreField, Start, BuilderType, false),
        ["another type's inner field"] = (CilOperation.LoadFieldAddress, Segment, SegmentType, false),
        ["a field of an integer"] = (CilOperation.StoreField, Count, Int32, false),
        ["a field of a constructed type"] = (CilOperation.LoadField, Instance(BuilderType), BuilderType, true),
        ["a field of the type constructed otherwise"] = (CilOperation.LoadField, Instance(SegmentType), BuilderType, false),
        ["the whole part"] = (CilOperation.LoadObject, Type(BuilderType), BuilderType, true),
        ["the part stored as another struct"] = (CilOperation.StoreObject, Type(SegmentType), BuilderType, false),
        ["the part cleared as another struct"] = (CilOperation.InitializeObject, Type(BuilderType), SegmentType, false),
        ["the part copied as another struct"] = (CilOperation.CopyObject, Type(BuilderType), SegmentType, false),
        ["an integer as one of the same width"] = (CilOperation.StoreObject, Type(UInt32), Int32, true),
        ["a bool written as stind.i1 does"] = (CilOperation.StoreObject, Type(SByte), Bool, true),
        ["a bool written as a char"] = (CilOperation.StoreObject, Type(Char), Bool, false),
        ["a bool read with a sign"] = (CilOperation.LoadObject, Type(SByte), Bool, false),
        ["an integer as a wider one"] = (CilOperation.StoreObject, Type(Int64), Int32, false),
        ["an integer as a struct"] = (CilOperation.StoreObject, Type(BuilderType), Int32, false),
        ["a reference as another class"] =
            (CilOperation.StoreObject, Type(CliTypeIdentity.Named(new("fixture"), "Fixture", "Owner", false)), Text, true),
        ["a reference as an integer"] = (CilOperation.StoreObject, Type(Int32), Text, false),
        ["an integer as a reference"] = (CilOperation.StoreObject, Type(Text), Int32, false),
        ["the part's address passed as it is"] = (CilOperation.Call, Taking(BuilderType), BuilderType, true),
        ["the part's address passed as another struct's"] = (CilOperation.Call, Taking(SegmentType), BuilderType, false),
        ["the part's address passed to a method of another object"] = (CilOperation.CallVirtual, Taking(SegmentType), BuilderType, false),
        ["the part's address passed as a pointer"] = (CilOperation.Call, Taking(null), BuilderType, false),
        ["an object passed as one"] = (CilOperation.Call, Receiver, Basket, true),
        ["an object passed as another class"] = (CilOperation.Call, Receiver, Text, true),
        ["a struct's address passed as an object"] = (CilOperation.Call, Receiver, BuilderType, false),
        ["an object passed as an address"] = (CilOperation.Call, Taking(BuilderType), Basket, false),
        ["another instruction"] = (CilOperation.Pop, new CilOperand.None(), BuilderType, true),
    };
}
