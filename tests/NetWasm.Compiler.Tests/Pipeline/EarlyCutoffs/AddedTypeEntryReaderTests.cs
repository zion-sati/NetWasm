// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedTypeEntryReaderTests
{
    private static readonly RuntimeTypeTableFacts Nothing = new(false, false, false, false);
    private static readonly RuntimeTypeTableFacts Everything = new(true, true, true, true);
    private static readonly CliTypeIdentity Outer = CliTypeIdentity.Named(App, "", "Outer", false);
    private static readonly AddedType Added = new(new(new(App, 0x02000005), "", "Added", false, [], []) { Attributes = 0x100 },
        CliTypeIdentity.Named(App, "", "Added", false), 3, new(40, 24, [8, 16]));

    private static readonly ProgramNumbers Numbers = ProgramNumbers.None with
    {
        Types = ProgramNumbers.None.Types.Add(Outer.CanonicalName, new(12, 12)),
        Assemblies = [new("Library"), App],
    };

    [Fact]
    public void TheEntryIsWhatTheProgramCanAskFor()
    {
        var asked = Read(Added with { DeclaringType = Outer }, Everything, Numbers);
        var unasked = Read(Added with { DeclaringType = Outer }, Nothing, ProgramNumbers.None);

        Assert.Equal((40, 24, 3, 12, 2, 0x100), (asked.TypeId, asked.ObjectSize, asked.BaseTypeId, asked.RelatedTypeId, asked.AssemblyIndex, asked.TypeAttributes));
        Assert.Equal([8, 16], asked.ReferenceOffsets);
        Assert.Equal(RuntimeTypeFactsEncoding.Word(Added.Identity, Added.Definition), asked.Flags);
        Assert.Empty(asked.AssignableTypeIds);
        Assert.Null(asked.Value);
        Assert.Equal((40, 24, 3, 0, 0, 0, 0u), (unasked.TypeId, unasked.ObjectSize, unasked.BaseTypeId, unasked.RelatedTypeId, unasked.AssemblyIndex, unasked.TypeAttributes, unasked.Flags));
    }

    [Fact]
    public void TheInterfacesItConvertsToAreListed()
    {
        var entry = Read(Added with { AssignableTypeIds = [7, 9], ImplementedInterfaceTypeIds = [9] }, Everything, Numbers);

        Assert.Equal([7, 9], entry.AssignableTypeIds);
        Assert.Equal([9], entry.ImplementedInterfaceTypeIds);
    }

    [Fact]
    public void AStructHasTheLayoutOfItsValue()
    {
        var value = new RuntimeValueLayout(16, 8, [0]);

        Assert.Same(value, Read(Added with { Value = value }, Everything, Numbers).Value);
    }

    [Fact]
    public void ATypeThatIsNotNestedIsInNone() => Assert.Equal(0, Read(Added, Everything, Numbers).RelatedTypeId);

    [Fact]
    public void WhatTheTableCannotNameIsAnObstacle()
    {
        Assert.Equal("the program has no type of App", Obstacle(Added, Numbers with { Assemblies = [new("Library")] }));
        Assert.Equal($"the program does not have {Outer}, which {Added.Identity} is nested in", Obstacle(Added with { DeclaringType = Outer }, Numbers with { Types = ProgramNumbers.None.Types }));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AddedTypeEntryReader();

        Assert.Throws<ArgumentNullException>("type", () => reader.Read(null!, Nothing, Numbers));
        Assert.Throws<ArgumentNullException>("facts", () => reader.Read(Added, null!, Numbers));
        Assert.Throws<ArgumentNullException>("numbers", () => reader.Read(Added, Nothing, null!));
    }

    private static RuntimeTypeTableEntry Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers)
    {
        Assert.True(new AddedTypeEntryReader().Read(type, facts, numbers).Holds(out var entry, out var obstacle), obstacle);
        return entry;
    }

    private static string? Obstacle(AddedType type, ProgramNumbers numbers)
    {
        Assert.False(new AddedTypeEntryReader().Read(type, Everything, numbers).Holds(out _, out var obstacle));
        return obstacle;
    }
}
