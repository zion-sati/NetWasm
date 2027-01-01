// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EnumTablePlacerTests : IDisposable
{
    private static readonly PatchLedger Ledger = new(100, 1000, 1, 10, 20);
    private static readonly StringLayout OneLayout = new(40, 3, 8);
    private readonly LoadedFields _program = new("""
        public class Plain { } public class Box<T> { public enum Kind { Thin } } public enum Held { One } public enum Last { One }
        [System.Flags] public enum Mark : byte { Two = 2, One = 1 } public enum Other : long { One = -1 }
        """);

    public void Dispose() => _program.Dispose();

    [Fact]
    public void TheListOfEnumsGetsEachAddedOneWithItsTable()
    {
        var (plain, mark, other) = (Added("Plain", 7), Added("Mark", 8), Added("Other", 9));

        // An earlier edit added the first enum of the list.
        var placed = Place(Ledger with { Types = [plain, Added("Held", 5)] }, WithEnums(), [], mark, Added(CliTypeIdentity.SzArray(mark.Identity), 10), other);

        var list = Enums(placed);
        Assert.Equal([5, 6, 8, 9], list.Select(static type => type.TypeId.Value));
        Assert.Equal((true, false), (list[2].IsFlags, list[3].IsFlags));
        Assert.Equal([("One", 1ul), ("Two", 2ul)], list[2].Members.Select(static member => (member.Name, member.RawValue)));
        Assert.Equal(OneLayout, list[2].Members[0].NameLayout);
        Assert.Equal(OneLayout, Assert.Single(list[3].Members).NameLayout);
        // What reads the kept answers next has it.
        Assert.Equal(list.Select(static type => (type.TypeId.Value, type.Address.Value)),
            placed.Units.Answers.Get<ImmutableArray<EnumMetadataLayout>>(UnitQueryKind.EnumMetadata, "").Select(static type => (type.TypeId.Value, type.Address.Value)));
        // The name the program lacks, then the tables.
        var ledger = placed.Facts.PatchLedger!;
        Assert.Equal(["Two"], ledger.Strings.Select(static text => new string([.. text.CodeUnits.Select(static unit => (char)unit)])));
        Assert.Equal([ledger.Strings[0].Address, list[2].Address.Value, list[3].Address.Value], placed.AppendedTypes!.Data.Select(static data => data.Address));
        Assert.Equal(placed.AppendedTypes.Data[^1].Address + placed.AppendedTypes.Data[^1].Data.Length, ledger.NextAddress);
        // A later edit finds the list.
        Assert.Equal(list.Length, Last().With(new EnumListJoiner().Join(Plans(Program()), ledger.Enums).Layouts).Get<ImmutableArray<EnumMetadataLayout>>(UnitQueryKind.EnumMetadata, "").Length);
    }

    // The definition of a generic class's enum and its instantiations are entries of their own, and none counts as another.
    [Fact]
    public void AChangedEnumKeepsItsPlaceAndItsNumber()
    {
        var kind = Definition("Box.Kind");
        var held = Layout(kind, 11) with { EnumType = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(kind), [CliTypeIdentity.FromStackKind(CliValueKind.I4)]) };

        var placed = Place(Ledger, WithEnums(Layout(kind, 10) with { IsOpenDefinition = true }, held), ["Held", "Box.Kind", "Plain"], Added("Mark", 12));

        var list = Enums(placed);
        Assert.Equal([5, 6, 10, 11, 12], list.Select(static type => type.TypeId.Value));
        Assert.Equal(["One", "", "Thin", "Thin", "One Two"], list.Select(static type => string.Join(' ', type.Members.Select(static member => member.Name))));
        Assert.Equal([false, false, true, false, false], list.Select(static type => type.IsOpenDefinition));
        Assert.Equal(held.EnumType, list[3].EnumType);
        Assert.Equal(0, list[1].Address.Value);
        Assert.Equal(4, list.Where(static type => type.Address.Value >= 100).Select(static type => type.Address.Value).Distinct().Count());
    }

    [Fact]
    public void WhatTheTypesBringStaysBeforeIt()
    {
        var types = new AppendedTypeData([new(90, [1])], [], []);

        // The table starts at a multiple of eight.
        Assert.Equal([90, 104], Place(Ledger, WithEnums(), ["Held"], types).AppendedTypes!.Data.Select(static data => data.Address));
    }

    [Fact]
    public void WithoutAnEnumOrAListNothingChanges()
    {
        Assert.Null(Place(Ledger, WithEnums(), [], Added("Plain", 7)).AppendedTypes);
        // One that no code asks about.
        Assert.Null(Place(Ledger, WithEnums(), ["Other"]).AppendedTypes);
        Assert.Null(Place(Ledger, Last(), ["Held"], Added("Mark", 8)).AppendedTypes);
        Assert.Null(Place(null, WithEnums(), ["Held"]).AppendedTypes);
    }

    [Fact]
    public void WhatHasNoRoomSaysSo()
    {
        var end = Place(Ledger, WithEnums(), [], Added("Mark", 8)).Facts.PatchLedger!.NextAddress;

        Assert.Null(Obstacle(Ledger with { EndAddress = end }));
        Assert.Equal("the room for the static data of edits is full", Obstacle(Ledger with { EndAddress = end - 1 }));
        // Not even the names.
        Assert.Equal("the room for the static data of edits is full", Obstacle(Ledger with { EndAddress = 101 }));
        Assert.False(Placer(new Types(null, null, "full"), []).Place(Request(), Kept(Ledger, WithEnums()), Written(Edited()), _program.Services).Holds(out _, out var before));
        Assert.Equal("full", before);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (types, changed, strings, allocators, tables, joiner) = (new Types([], null), new Changed([]), new AddedStringPlacer(new StringObjectEncoder()), new StaticDataAllocatorFactory(), new EnumMetadataBuilderFactory(), new EnumListJoiner());
        var (placer, kept, written) = (Placer(types, []), Kept(Ledger, WithEnums()), Written(Edited()));

        Assert.Throws<ArgumentNullException>("types", () => new EnumTablePlacer(null!, changed, strings, allocators, tables, joiner));
        Assert.Throws<ArgumentNullException>("changed", () => new EnumTablePlacer(types, null!, strings, allocators, tables, joiner));
        Assert.Throws<ArgumentNullException>("strings", () => new EnumTablePlacer(types, changed, null!, allocators, tables, joiner));
        Assert.Throws<ArgumentNullException>("allocators", () => new EnumTablePlacer(types, changed, strings, null!, tables, joiner));
        Assert.Throws<ArgumentNullException>("tables", () => new EnumTablePlacer(types, changed, strings, allocators, null!, joiner));
        Assert.Throws<ArgumentNullException>("joiner", () => new EnumTablePlacer(types, changed, strings, allocators, tables, null!));
        Assert.Throws<ArgumentNullException>("request", () => placer.Place(null!, kept, written, _program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => placer.Place(Request(), null!, written, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => placer.Place(Request(), kept, written, null!));
    }

    private string? Obstacle(PatchLedger ledger) =>
        Placer(new Types([Added("Mark", 8)], null), []).Place(Request(), Kept(ledger, WithEnums()), Written(Edited()), _program.Services).Holds(out _, out var obstacle) ? null : obstacle;

    private KeptCompilation Place(PatchLedger? ledger, UnitAnswers last, string[] changed, params ImmutableArray<AppendedType> added) => Place(ledger, last, changed, null, added);

    private KeptCompilation Place(PatchLedger? ledger, UnitAnswers last, string[] changed, AppendedTypeData? data, params ImmutableArray<AppendedType> added)
    {
        Assert.True(Placer(new Types(added, data), changed).Place(Request(), Kept(ledger, last), Written(Edited()), _program.Services).Holds(out var placed, out var obstacle), obstacle);
        return placed;
    }

    private EnumTablePlacer Placer(Types types, string[] changed) => new(types, new Changed([.. changed.Select(name => Definition(name).Key)]), new AddedStringPlacer(new StringObjectEncoder()), new StaticDataAllocatorFactory(),
        new EnumMetadataBuilderFactory(), new EnumListJoiner());

    private EarlyCutoffRequest Request() => RoundFixtures.Request() with { Metadata = _program.Metadata };

    private static KeptCompilation Kept(PatchLedger? ledger, UnitAnswers last) => RoundFixtures.Kept(ledger: ledger) with { Plans = Plans(Program()) with { Layouts = new(new Dictionary<(UnitQueryKind, string), ReadOnlyMemory<byte>>()) }, Units = new(new(UnitStore.Empty), new(last)) };

    // The list is one of the kept layouts, as in a kept program.
    private UnitAnswers WithEnums(params EnumMetadataLayout[] more) => EditedMethodFixtures.Last((UnitQueryKind.StringLayout, "One", OneLayout)).With(new(new Dictionary<(UnitQueryKind, string), ReadOnlyMemory<byte>>
    {
        [(UnitQueryKind.EnumMetadata, "")] = AppendedLayout.Of(UnitQueryKind.EnumMetadata, "", (ImmutableArray<EnumMetadataLayout>)[Layout(Definition("Held"), 5), Layout(Definition("Last"), 6), .. more]).Answer,
    }));

    private static EnumMetadataLayout Layout(TypeDefinitionModel definition, int typeId) =>
        new(definition.Key, CliTypeIdentity.FromDefinition(definition), typeId, 0, CliTypeIdentity.FromStackKind(CliValueKind.I4), false, false, []);

    private TypeDefinitionModel Definition(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && (type.Name == name || name == "Box.Kind" && type.Name.EndsWith("Kind", StringComparison.Ordinal)));

    private AppendedType Added(string name, int typeId) => Added(CliTypeIdentity.FromDefinition(Definition(name)), typeId);

    private static AppendedType Added(CliTypeIdentity identity, int typeId) => new(identity, typeId, []);

    private static ImmutableArray<EnumMetadataLayout> Enums(KeptCompilation placed) => EditedMethodFixtures.Last().With(placed.Plans.Layouts).Get<ImmutableArray<EnumMetadataLayout>>(UnitQueryKind.EnumMetadata, "");

    private sealed class Types(ImmutableArray<AppendedType>? added, AppendedTypeData? data, string? obstacle = null) : IAppendedTypePlacer
    {
        public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata) => obstacle is not null
            ? CutoffFinding<KeptCompilation>.Blocked(obstacle)
            : kept with { AppendedTypes = data, Facts = kept.Facts with { PatchLedger = kept.Facts.PatchLedger is { } ledger ? ledger with { Types = [.. ledger.Types, .. added ?? []] } : null } };
    }

    private sealed class Changed(EntityKey[] changed) : IChangedEnumReader
    {
        public IReadOnlySet<EntityKey> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata) => changed.ToHashSet();
    }
}
