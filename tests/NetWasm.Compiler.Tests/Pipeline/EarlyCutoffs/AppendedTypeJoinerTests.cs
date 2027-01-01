// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeJoinerTests
{
    private static readonly CliTypeIdentity Had = CliTypeIdentity.Named(App, "Some", "Had", false);
    private static readonly AppendedTypeJoiner Joiner = new(new NullableTypeResolver());

    [Fact]
    public void ThePlansHaveTheTypesEditsAdded()
    {
        var plans = Plans(Program() with { AllocatedTypes = [Had], RuntimeTypes = [Had] }) with
        {
            Numbers = ProgramNumbers.None with { Types = ImmutableDictionary<string, TypeNumber>.Empty.Add(Had.CanonicalName, new(1, 2)) },
            Layouts = new(new Dictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>> { [(UnitQueryKind.ObjectLayout, "had")] = new byte[] { 1 } }),
        };
        var types = ImmutableArray.Create(
            new AppendedType(CliTypeIdentity.Named(App, "Some", "First", false), 7, [new(UnitQueryKind.ObjectLayout, "first", [2]), new(UnitQueryKind.ValueLayout, "first", [3])]) { Definition = new(App, 0x02000005), IsAbstract = false, IsDelegate = true },
            new AppendedType(CliTypeIdentity.Named(App, "", "Second", true), 8, [new(UnitQueryKind.ObjectLayout, "second", [4])]) { Definition = new(App, 0x02000006) });
        var (first, second) = (CliTypeIdentity.Named(App, "Some", "First", false), CliTypeIdentity.Named(App, "", "Second", true));

        var joined = Joiner.Join(plans, types);

        Assert.Equal([(Had.CanonicalName, new TypeNumber(1, 2)), (first.CanonicalName, new(7, 7)), (second.CanonicalName, new(8, 8))],
            joined.Numbers.Types.OrderBy(static type => type.Value.TypeId).Select(static type => (type.Key, type.Value)));
        Assert.Equal([1, 2, 3, 4], joined.Layouts.Answers.Values.Select(static answer => (int)answer.Span[0]).Order());
        Assert.Equal(3, joined.Layouts.Answers[(UnitQueryKind.ValueLayout, "first")].Span[0]);
        // A later edit may box the struct.
        Assert.Equal([Had, first, second], joined.Program.AllocatedTypes);
        Assert.Equal([first, second], joined.Program.AddedLists.Uninitialized);
        Assert.Equal([new(first, 7), new MetadataTypeDescriptorLayout(second, 8)], joined.Program.AddedLists.Described);
        Assert.Equal([first], joined.Program.AddedLists.Delegates);
        Assert.Equal([Had, first, second], joined.Program.RuntimeTypes);
        Assert.Equal([0x02000005, 0x02000006], joined.Program.AppendedDefinitions.Select(static type => type.MetadataToken).Order());
        Assert.Equal([first, second], joined.Program.AppendedTypes.OrderByDescending(static type => type.FullName!.Length));
        // Those of a later edit join them.
        var later = Joiner.Join(joined, [new(CliTypeIdentity.Named(App, "", "Third", false), 9, []) { Definition = new(App, 0x02000007), IsAbstract = true }]).Program;
        Assert.Equal((3, 3), (later.AppendedTypes.Count, later.AppendedDefinitions.Count));
        Assert.Equal([Had, first, second], later.AllocatedTypes);
        Assert.Equal([first, second], later.AddedLists.Uninitialized);
        Assert.Equal([first], later.AddedLists.Delegates);
        Assert.Equal([7, 8, 9], later.AddedLists.Described.Select(static type => type.TypeId.Value));
    }

    // An array has no definition that an edit could change.
    [Fact]
    public void OnlyADeclaredTypeIsAmongTheDefinitionsEditsAdded()
    {
        var array = CliTypeIdentity.SzArray(Had);

        var joined = Joiner.Join(Plans(Program()), [new(array, 7, [])]).Program;

        Assert.Empty(joined.AppendedDefinitions);
        Assert.Equal([array], joined.AppendedTypes);
        Assert.Equal([array], joined.RuntimeTypes);
    }

    // The code that asks for the T of a nullable lists the nullables. An object of one is of the T.
    [Fact]
    public void ANullableIsListedAndHasNoObjects()
    {
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Nullable`1", true), [CliTypeIdentity.Named(App, "", "Second", true)]);

        var joined = Joiner.Join(Plans(Program()), [new(nullable, 7, [])]).Program;

        Assert.Empty(joined.AllocatedTypes);
        Assert.Empty(joined.AddedLists.Uninitialized);
        Assert.Empty(joined.AddedLists.Described);
        Assert.Equal([new MetadataTypeDescriptorLayout(nullable, 7)], joined.AddedLists.Constructed);
    }

    [Fact]
    public void PlansWithoutAddedTypesStayTheSame()
    {
        var plans = Plans(Program());

        Assert.Same(plans, Joiner.Join(plans, []));
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new AppendedTypeJoiner(null!));
        Assert.Throws<ArgumentNullException>("plans", () => Joiner.Join(null!, []));
    }
}
