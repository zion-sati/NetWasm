// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeEncoderTests
{
    private static readonly EntityKey FirstField = new(App, 0x04000001), SecondField = new(App, 0x04000002), NestedField = new(App, 0x04000003);
    private static readonly AddedType First = Added(0x02000005, "First", false, 40, FirstField), Second = Added(0x02000006, "Second", true, 41, SecondField);
    private static readonly CliTypeIdentity Number = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4, true);

    // The answers of a later compile, read from what the ledger keeps, are those of this one.
    [Fact]
    public void TheLedgerKeepsHowTheTypesLie()
    {
        var value = new ValueLayout(Second.Identity, 8, 8, [0]);
        var types = new AppendedTypeEncoder().Encode(new([First, Second], [(FirstField, new(8) { Type = Number }), (SecondField, new(0) { Type = Number }), (NestedField, new(12) { Type = Number })], [], [value]), ProgramNumbers.None);

        Assert.Equal([(First.Identity, 40), (Second.Identity, 41)], types.Select(static type => (type.Identity, type.TypeId)));
        Assert.Equal([First.Definition.Key, Second.Definition.Key], types.Select(static type => type.Definition));
        Assert.Equal([7, 5], types.Select(static type => type.Layouts.Length));
        var last = Last().With(new(types.SelectMany(static type => type.Layouts).ToDictionary(static layout => (layout.Kind, layout.Key), static layout => new ReadOnlyMemory<byte>(layout.Answer))));
        foreach (var type in new[] { First, Second })
        {
            Assert.Equal(24, last.Get<ObjectLayout>(UnitQueryKind.ObjectLayout, type.Identity.CanonicalName).Size);
            Assert.Equal(type.Layout.TypeId.Value, last.Get<ObjectLayout>(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(type.Definition.Key)).TypeId.Value);
            var found = last.Get<UnitLookup<ObjectLayout>>(UnitQueryKind.ObjectLayoutLookup, type.Identity.CanonicalName);
            Assert.Equal((true, 24), (found.Found, found.Value.Size));
            Assert.False(last.Get<bool>(UnitQueryKind.Finalizable, type.Identity.CanonicalName));
        }
        Assert.Equal(8, last.Get<FieldLayout>(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(FirstField)).Offset);
        Assert.Equal(0, last.Get<FieldLayout>(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(SecondField)).Offset);
        Assert.Equal(12, last.Get<FieldLayout>(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(NestedField)).Offset);
        Assert.Equal([0], last.Get<ValueLayout>(UnitQueryKind.ValueLayout, Second.Identity.CanonicalName).ReferenceOffsets);
        Assert.Throws<ArgumentNullException>("layouts", () => new AppendedTypeEncoder().Encode(null!, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("numbers", () => new AppendedTypeEncoder().Encode(new([], [], [], []), null!));
    }

    // The first instantiation of a generic type brings its definition, whose methods and fields the program had no use for.
    [Fact]
    public void AnInstantiationHasItsOwnFieldsAndOnlyTheFirstItsDefinition()
    {
        var box = Added(0x02000007, "Box`1", false, 42, FirstField);
        var type = box with { Identity = CliTypeIdentity.GenericInstantiation(box.Identity, [Number]) };
        var layouts = new AddedTypeLayouts([type], [], [("Box`1<int>::Value", new(8) { Type = Number })], []);
        ImmutableArray<AppendedType> Encode(params string[] had) =>
            new AppendedTypeEncoder().Encode(layouts, ProgramNumbers.None with { Types = ProgramNumbers.None.Types.AddRange(had.Select(static name => KeyValuePair.Create(name, new TypeNumber(7, 7)))) });

        var first = Assert.Single(Encode(box.Identity.CanonicalName, box.Identity.CanonicalName + "Other<int>"));
        Assert.Equal(box.Definition.Key, first.Definition);
        Assert.Null(Assert.Single(Encode(box.Identity.CanonicalName + "<string>")).Definition);
        Assert.Equal([UnitQueryKind.ObjectLayout, UnitQueryKind.ObjectLayoutLookup, UnitQueryKind.Finalizable, UnitQueryKind.InstanceField], first.Layouts.Select(static layout => layout.Kind));
        Assert.Equal("Box`1<int>::Value", first.Layouts[^1].Key);
    }

    // System.Array describes every one of them, and none is its first.
    [Fact]
    public void AnArrayHasNoDefinitionOfItsOwn()
    {
        var array = Added(0x02000008, "Array", false, 43, FirstField);
        var described = array with { Definition = array.Definition with { IsAbstract = true } };
        foreach (var identity in new[] { CliTypeIdentity.SzArray(Number), CliTypeIdentity.Array(Number, 2) })
        {
            var type = Assert.Single(new AppendedTypeEncoder().Encode(new([described with { Identity = identity }], [], [], []), ProgramNumbers.None));

            Assert.Equal((identity, 43, null, false), (type.Identity, type.TypeId, type.Definition, type.IsAbstract));
            Assert.Equal([UnitQueryKind.ObjectLayout, UnitQueryKind.ObjectLayoutLookup, UnitQueryKind.Finalizable], type.Layouts.Select(static layout => layout.Kind));
        }
        Assert.True(Assert.Single(new AppendedTypeEncoder().Encode(new([described], [], [], []), ProgramNumbers.None)).IsAbstract);
    }

    // A later whole compile takes the others as boxed.
    [Fact]
    public void ARefStructHasNoObjects()
    {
        var pair = Added(0x02000008, "Pair", true, 43, FirstField);

        Assert.False(Assert.Single(new AppendedTypeEncoder().Encode(new([pair], [], [], []), ProgramNumbers.None)).IsAbstract);
        Assert.True(Assert.Single(new AppendedTypeEncoder().Encode(new([pair with { Definition = pair.Definition with { IsByRefLike = true } }], [], [], []), ProgramNumbers.None)).IsAbstract);
    }

    [Fact]
    public void ADelegateTypeIsKeptAsOne()
    {
        var type = Added(0x02000008, "Asked", false, 43, FirstField);

        Assert.False(Assert.Single(new AppendedTypeEncoder().Encode(new([type], [], [], []), ProgramNumbers.None)).IsDelegate);
        Assert.True(Assert.Single(new AppendedTypeEncoder().Encode(new([type with { Definition = type.Definition with { IsDelegate = true } }], [], [], []), ProgramNumbers.None)).IsDelegate);
    }

    private static AddedType Added(int token, string name, bool isValueType, int number, EntityKey field) => new(
        new(new(App, token), "Some", name, isValueType, [field], []), CliTypeIdentity.Named(App, "Some", name, isValueType), 3, new(number, 24, [8]));
}
