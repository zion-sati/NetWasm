// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeJoinerTests
{
    private static readonly CliTypeIdentity Had = CliTypeIdentity.Named(App, "Some", "Had", false);

    [Fact]
    public void ThePlansHaveTheTypesEditsAdded()
    {
        var plans = Plans(Program() with { AllocatedTypes = [Had], RuntimeTypes = [Had] }) with
        {
            Numbers = ProgramNumbers.None with { Types = ImmutableDictionary<string, TypeNumber>.Empty.Add(Had.CanonicalName, new(1, 2)) },
            Layouts = new(new Dictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>> { [(UnitQueryKind.ObjectLayout, "had")] = new byte[] { 1 } }),
        };
        var types = ImmutableArray.Create(
            new AppendedType(CliTypeIdentity.Named(App, "Some", "First", false), 7, [new(UnitQueryKind.ObjectLayout, "first", [2]), new(UnitQueryKind.ValueLayout, "first", [3])]) { Definition = new(App, 0x02000005), IsAbstract = false },
            new AppendedType(CliTypeIdentity.Named(App, "", "Second", true), 8, [new(UnitQueryKind.ObjectLayout, "second", [4])]) { Definition = new(App, 0x02000006) });
        var (first, second) = (CliTypeIdentity.Named(App, "Some", "First", false), CliTypeIdentity.Named(App, "", "Second", true));

        var joined = new AppendedTypeJoiner().Join(plans, types);

        Assert.Equal([(Had.CanonicalName, new TypeNumber(1, 2)), (first.CanonicalName, new(7, 7)), (second.CanonicalName, new(8, 8))],
            joined.Numbers.Types.OrderBy(static type => type.Value.TypeId).Select(static type => (type.Key, type.Value)));
        Assert.Equal([1, 2, 3, 4], joined.Layouts.Answers.Values.Select(static answer => (int)answer.Span[0]).Order());
        Assert.Equal(3, joined.Layouts.Answers[(UnitQueryKind.ValueLayout, "first")].Span[0]);
        // No object is of a struct that an edit adds, nor of an abstract class.
        Assert.Equal([Had, first], joined.Program.AllocatedTypes);
        Assert.Equal([first], joined.Program.AddedLists.Uninitialized);
        Assert.Equal([new(first, 7), new MetadataTypeDescriptorLayout(second, 8)], joined.Program.AddedLists.Described);
        Assert.Equal([Had, first, second], joined.Program.RuntimeTypes);
        Assert.Equal([0x02000005, 0x02000006], joined.Program.AppendedDefinitions.Select(static type => type.MetadataToken).Order());
        Assert.Equal([first, second], joined.Program.AppendedTypes.OrderByDescending(static type => type.FullName!.Length));
        // Those of a later edit join them.
        var later = new AppendedTypeJoiner().Join(joined, [new(CliTypeIdentity.Named(App, "", "Third", false), 9, []) { Definition = new(App, 0x02000007), IsAbstract = true }]).Program;
        Assert.Equal((3, 3), (later.AppendedTypes.Count, later.AppendedDefinitions.Count));
        Assert.Equal([Had, first], later.AllocatedTypes);
        Assert.Equal([first], later.AddedLists.Uninitialized);
        Assert.Equal([7, 8, 9], later.AddedLists.Described.Select(static type => type.TypeId.Value));
    }

    // An array has no definition that an edit could change.
    [Fact]
    public void OnlyADeclaredTypeIsAmongTheDefinitionsEditsAdded()
    {
        var array = CliTypeIdentity.SzArray(Had);

        var joined = new AppendedTypeJoiner().Join(Plans(Program()), [new(array, 7, [])]).Program;

        Assert.Empty(joined.AppendedDefinitions);
        Assert.Equal([array], joined.AppendedTypes);
        Assert.Equal([array], joined.RuntimeTypes);
    }

    [Fact]
    public void PlansWithoutAddedTypesStayTheSame()
    {
        var plans = Plans(Program());

        Assert.Same(plans, new AppendedTypeJoiner().Join(plans, []));
        Assert.Throws<ArgumentNullException>("plans", () => new AppendedTypeJoiner().Join(null!, []));
    }
}
