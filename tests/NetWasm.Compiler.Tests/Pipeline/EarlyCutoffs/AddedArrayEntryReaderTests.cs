// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedArrayEntryReaderTests
{
    private static readonly AssemblyIdentity Core = new("Core");
    private static readonly RuntimeTypeTableFacts Nothing = new(false, false, default);
    private static readonly RuntimeTypeTableFacts Everything = new(true, true, new(true, true, true, true, true, true));
    private static readonly TypeDefinitionModel Array = new(new(Core, 0x02000009), "System", "Array", false, [], []) { Attributes = 0x81 };
    private static readonly CliTypeIdentity Item = CliTypeIdentity.Named(App, "", "Item", false), Number = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly ProgramNumbers Numbers = ProgramNumbers.None with
    {
        Types = ProgramNumbers.None.Types.Add(Item.CanonicalName, new(12, 12)).Add(Number.CanonicalName, new(13, 13)).Add(CliTypeIdentity.SzArray(Item).CanonicalName, new(14, 14)),
        Assemblies = [Core, App],
    };

    [Fact]
    public void TheEntryTellsTheElementAndItsAssembly()
    {
        var type = Of(CliTypeIdentity.SzArray(Item)) with { AssignableTypeIds = [7, 9], ImplementedInterfaceTypeIds = [9] };

        var (asked, unasked) = (Read(type, Everything, Numbers), Read(type, Nothing, Numbers with { Assemblies = [] }));

        Assert.Equal((40, 24, 3, 12, 2, 0x2101), (asked.TypeId, asked.ObjectSize, asked.BaseTypeId, asked.RelatedTypeId, asked.AssemblyIndex, asked.TypeAttributes));
        Assert.Equal(RuntimeTypeFactsEncoding.Word(type.Identity, Array), asked.Flags);
        Assert.Equal([8, 16], asked.ReferenceOffsets);
        Assert.Equal([7, 9], asked.AssignableTypeIds);
        Assert.Equal([9], asked.ImplementedInterfaceTypeIds);
        Assert.Equal((40, 0, 0, 0, asked.Flags), (unasked.TypeId, unasked.RelatedTypeId, unasked.AssemblyIndex, unasked.TypeAttributes, unasked.Flags));
    }

    [Fact]
    public void AnArrayOfArraysIsOfTheInnermostElementsAssembly()
    {
        var (jagged, numbers) = (Read(Of(CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(Item))), Everything, Numbers), Read(Of(CliTypeIdentity.Array(Number, 2)), Everything, Numbers));

        Assert.Equal((14, 2), (jagged.RelatedTypeId, jagged.AssemblyIndex));
        // A primitive type is of no assembly of its own.
        Assert.Equal((13, 1), (numbers.RelatedTypeId, numbers.AssemblyIndex));
    }

    [Fact]
    public void WhatTheTableCannotNameIsAnObstacle()
    {
        var type = Of(CliTypeIdentity.SzArray(Item));

        Assert.Equal("the program has no type of App", Obstacle(type, Numbers with { Assemblies = [Core] }));
        Assert.Equal($"the program does not have {Item}, the element of {type.Identity}", Obstacle(type, Numbers with { Types = ProgramNumbers.None.Types }));
    }

    // The two readers of the table's entries, each for its types.
    [Fact]
    public void AnArrayIsDescribedByItsElementAndAnyOtherByItsDefinition()
    {
        var (arrays, definitions) = (new Marked("array"), new Marked("definition"));
        var reader = new ShapedTypeEntryReader(arrays, definitions);

        Assert.Equal("array", Obstacle(reader, Of(CliTypeIdentity.SzArray(Item)), Numbers));
        Assert.Equal("array", Obstacle(reader, Of(CliTypeIdentity.Array(Item, 2)), Numbers));
        Assert.Equal("definition", Obstacle(reader, Of(Item), Numbers));
        Assert.Throws<ArgumentNullException>("arrays", () => new ShapedTypeEntryReader(null!, definitions));
        Assert.Throws<ArgumentNullException>("definitions", () => new ShapedTypeEntryReader(arrays, null!));
        Assert.Throws<ArgumentNullException>("type", () => reader.Read(null!, Nothing, Numbers));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (reader, type) = (new AddedArrayEntryReader(), Of(CliTypeIdentity.SzArray(Item)));

        Assert.Throws<ArgumentNullException>("type", () => reader.Read(null!, Nothing, Numbers));
        Assert.Throws<ArgumentNullException>("facts", () => reader.Read(type, null!, Numbers));
        Assert.Throws<ArgumentNullException>("numbers", () => reader.Read(type, Nothing, null!));
    }

    private static AddedType Of(CliTypeIdentity type) => new(Array, type, 3, new(40, 24, [8, 16]));

    private static RuntimeTypeTableEntry Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers)
    {
        Assert.True(new AddedArrayEntryReader().Read(type, facts, numbers).Holds(out var entry, out var obstacle), obstacle);
        return entry;
    }

    private static string? Obstacle(AddedType type, ProgramNumbers numbers) => Obstacle(new AddedArrayEntryReader(), type, numbers);

    private static string? Obstacle(IAddedTypeEntryReader reader, AddedType type, ProgramNumbers numbers)
    {
        Assert.False(reader.Read(type, Everything, numbers).Holds(out _, out var obstacle));
        return obstacle;
    }

    private sealed class Marked(string mark) : IAddedTypeEntryReader
    {
        public CutoffFinding<RuntimeTypeTableEntry> Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers) => CutoffFinding<RuntimeTypeTableEntry>.Blocked(mark);
    }
}
