// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedStaticFieldPlannerTests
{
    private static readonly PatchLedger Ledger = new(101, 200, 7, 10, 20);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4), Text = CliTypeIdentity.Named(App, "", "Text", false),
        Pair = CliTypeIdentity.Named(App, "", "Pair", true);

    // The table has its count and the two roots of the last compile before the entries of the ones added.
    [Fact]
    public void EachMissingFieldGetsStorageAndItsReferencesAnEntry()
    {
        var planned = Plan(Ledger, Field(3, Pair), Field(2, Int), Field(1, Int), Field(4, Text), Field(2, Int));

        Assert.Equal([(2, 104), (3, 108), (4, 124)], planned.Layouts.Select(static field => (int.Parse(field.Key.Key[^1..], CultureInfo.InvariantCulture), field.Value.Address.Value)).Order());
        Assert.Equal([(52, 112), (56, 120), (60, 124)], planned.Added.Select(static entry => (entry.Address, BitConverter.ToInt32(entry.Data.AsSpan()))));
        Assert.Equal(128, planned.Ledger.NextAddress);
        Assert.Equal([(104, 4, 0), (108, 16, 2), (124, 4, 1)],
            planned.Ledger.StaticFields.Select(static field => (field.Address, field.Size, field.Roots.Length)));
    }

    // Its type is one that the C# compiler made for the size, which nothing asks for.
    [Fact]
    public void AFieldOfConstantsHasItsBytes()
    {
        var constants = Field(8, CliTypeIdentity.Named(App, "", "Of9Bytes", true)) with { InitialData = [1, 2, 3, 4, 5, 6, 7, 8, 9] };

        var planned = Plan(Ledger with { NextAddress = 105 }, constants, Field(9, Int));

        var bytes = Assert.Single(planned.Added);
        Assert.Equal(112, bytes.Address);
        Assert.Equal(constants.InitialData, bytes.Data);
        Assert.Equal([(112, 9, 0), (124, 4, 0)], planned.Ledger.StaticFields.Select(static field => (field.Address, field.Size, field.Roots.Length)));
        Assert.Equal(new ValueLayout(constants.SignatureType, 9, 1, []), Assert.Single(planned.ConstantTypes).Value with { ReferenceOffsets = [] });
        Assert.Empty(Plan(Ledger, Field(2, Int) with { InitialData = [1, 0, 0, 0] }).ConstantTypes);
        // The page has them, and code that names them again asks for the type again.
        var again = Plan(planned.Ledger, constants);
        Assert.Empty(again.Added);
        Assert.Equal(planned.ConstantTypes.Keys, again.ConstantTypes.Keys);
        // An ordinary field that is placed already says nothing of its type.
        Assert.Empty(Plan(planned.Ledger, constants with { InitialData = [] }).ConstantTypes);
        Assert.Equal("the room for the static data of edits is full", Obstacle(Ledger with { EndAddress = 112 }, constants));
    }

    // Each instantiation's is placed by itself, and by what the code asks for it.
    [Fact]
    public void AFieldOfAnInstantiationIsPlacedForThatOneAlone()
    {
        var (ofInt, ofText) = (Of(Int), Of(Text));

        var planned = Place(Ledger, ofText, ofInt, ofInt);

        Assert.Equal([(UnitQueryKind.StaticField, ofText.CanonicalName), (UnitQueryKind.StaticField, ofInt.CanonicalName)], planned.Layouts.Keys.OrderBy(static field => field.Key, StringComparer.Ordinal));
        Assert.Equal([ofInt.CanonicalName, ofText.CanonicalName], planned.Ledger.StaticFields.OrderBy(static field => field.Size + field.Roots.Length).Select(static field => field.Constructed));
        Assert.Single(planned.Added);
        // The next edit finds both where they are, and one that the last whole compile placed too.
        var again = Place(planned.Ledger, ofText, ofInt, Of(Pair));
        Assert.Same(planned.Ledger, again.Ledger);
        Assert.Equal(planned.Layouts.Add((UnitQueryKind.StaticField, Of(Pair).CanonicalName), new(28)), again.Layouts);

        static FieldInstanceModel Of(CliTypeIdentity argument) => new(Field(7, argument), CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(App, "", "Each`1", false), [argument]), argument);
    }

    [Fact]
    public void AFieldAnEarlierEditAddedStaysWhereItIs()
    {
        var earlier = Plan(Ledger, Field(4, Text)).Ledger;

        var planned = Plan(earlier, Field(4, Text), Field(5, Text));

        Assert.Equal([104, 108], planned.Layouts.Values.Select(static field => field.Address.Value).Order());
        Assert.Equal(56, Assert.Single(planned.Added).Address);
        Assert.Equal(2, planned.Ledger.StaticFields.Length);
    }

    // Its bytes and its entry are the running program's already.
    [Fact]
    public void AFieldAnEditTookAwayIsWhereItWas()
    {
        var planned = Plan(Ledger, Field(6, Text));

        Assert.Equal(24, Assert.Single(planned.Layouts).Value.Address.Value);
        Assert.Empty(planned.Added);
        Assert.Same(Ledger, planned.Ledger);
    }

    [Fact]
    public void FullRoomNamesItself()
    {
        Assert.Equal("the room for the static data of edits is full", Obstacle(Ledger with { EndAddress = 107 }, Field(2, Int)));
        Assert.Equal(108, Plan(Ledger with { EndAddress = 108 }, Field(2, Int)).Ledger.NextAddress);
        Assert.Equal("the room for the static fields of edits is full", Obstacle(Ledger, Field(2, Text), Field(3, Pair), Field(4, Text)));
    }

    [Fact]
    public void ATypeTheProgramLacksIsNamed()
    {
        var field = Field(2, CliTypeIdentity.Primitive("i8", CliValueKind.I8));

        Assert.Equal($"F2 is of {field.SignatureType.CanonicalName}, which the program does not have", Obstacle(Ledger, field));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var planner = Planner();

        Assert.Throws<ArgumentNullException>("fields", () => new EditedStaticFieldPlanner(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => planner.Plan(null!, Ledger, Running, LastFields(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("ledger", () => planner.Plan(Edited(), null!, Running, LastFields(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("plans", () => planner.Plan(Edited(), Ledger, null!, LastFields(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("last", () => planner.Plan(Edited(), Ledger, Running, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => planner.Plan(Edited(), Ledger, Running, LastFields(), null!));
    }

    // A program with two roots of the five its table at 40 has room for, and a field an edit took away.
    private static UnitPlans Running => Plans(Program()) with
    {
        Numbers = new()
        {
            StaticRoots = [16, 24],
            StaticRootCapacity = 5,
            StaticData = ProgramNumbers.None.StaticData.Add(new(StaticDataKind.StaticRootTable, ""), new(40, 24))
                .Add(new(StaticDataKind.StaticField, Field(6, Text).Key.ToString()), new(24, 4))
                .Add(new(StaticDataKind.ConstructedStaticField, new FieldInstanceModel(Field(7, Pair), CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(App, "", "Each`1", false), [Pair]), Pair).CanonicalName), new(28, 16)),
        },
    };

    // The last compile has the first field.
    private static UnitAnswers LastFields() => Last(
        (UnitQueryKind.StaticFieldOfDefinition, UnitQueryKeys.Of(Field(1, Int).Key), new StaticFieldLayout(16)),
        (UnitQueryKind.ValueLayout, Int.CanonicalName, new ValueLayout(Int, 4, 4, [])),
        (UnitQueryKind.ValueLayout, Text.CanonicalName, new ValueLayout(Text, 4, 4, [0])),
        (UnitQueryKind.ValueLayout, Pair.CanonicalName, new ValueLayout(Pair, 16, 4, [4, 12])));

    private static EditedStaticFields Plan(PatchLedger ledger, params FieldDefinitionModel[] fields) => Place(ledger, [.. fields.Select(Own)]);

    private static EditedStaticFields Place(PatchLedger ledger, params FieldInstanceModel[] fields)
    {
        Assert.True(Planner(fields).Plan(Edited(EditedMethodFixtures.Analysis(Method(0x06000001))), ledger, Running, LastFields(), EditedMethodFixtures.Metadata()).Holds(out var planned, out var obstacle), obstacle);
        return planned;
    }

    private static string? Obstacle(PatchLedger ledger, params FieldDefinitionModel[] fields)
    {
        Assert.False(Planner([.. fields.Select(Own)]).Plan(Edited(EditedMethodFixtures.Analysis(Method(0x06000001))), ledger, Running, LastFields(), EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        return obstacle;
    }

    // Each planner reads the fields the edit is given.
    private static EditedStaticFieldPlanner Planner(params FieldInstanceModel[] fields) =>
        new(EmissionFixtures.Fake<IAppendableStaticFieldReader>((_, _) => fields));

    private static FieldInstanceModel Own(FieldDefinitionModel field) => new(field, CliTypeIdentity.Named(App, "", "C", false), field.SignatureType);

    private static FieldDefinitionModel Field(int number, CliTypeIdentity type) =>
        new(new(App, 0x04000000 + number), new(App, 0x02000001), $"F{number}", type.StackKind, true) { SignatureType = type };
}
