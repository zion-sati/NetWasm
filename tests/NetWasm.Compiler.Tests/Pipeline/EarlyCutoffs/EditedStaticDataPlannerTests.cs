// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedStaticDataPlannerTests
{
    private static readonly PatchLedger Before = new(100, 200, 1, 10, 20), WithStrings = Before with { NextAddress = 104 },
        WithFields = WithStrings with { NextAddress = 112 };
    private static readonly (UnitQueryKind Kind, string Key) Field = (UnitQueryKind.StaticFieldOfDefinition, "field");

    private string? _blocked;

    // One after the other: each takes the room the one before it left.
    [Fact]
    public void TheFieldsFollowTheLiterals()
    {
        Assert.True(Plan(Before).Holds(out var planned, out _));

        Assert.Equal(new StringLayout(100, 1, 8), planned.Strings["a"]);
        Assert.Equal(new StaticFieldLayout(104), planned.Fields[Field]);
        Assert.Equal([100, 12], [planned.Added[0].Address, planned.Added[1].Address]);
        Assert.Same(WithFields, planned.Ledger);
        Assert.Same(Constants, planned.ConstantTypes);
        Assert.Same(Named, planned.TypeObjects);
    }

    [Theory]
    [InlineData("strings")]
    [InlineData("fields")]
    public void WhatIsInTheWayIsNamed(string blocked)
    {
        _blocked = blocked;

        Assert.False(Plan(Before).Holds(out _, out var obstacle));
        Assert.Equal(blocked, obstacle);
    }

    [Fact]
    public void WithoutALedgerNothingIsAdded()
    {
        Assert.True(Plan(null).Holds(out var planned, out _));
        Assert.Same(EditedStaticData.None, planned);
    }

    [Fact]
    public void NeedsItsActors()
    {
        Assert.Throws<ArgumentNullException>("strings", () => new EditedStaticDataPlanner(null!, Fields(), TypeObjects()));
        Assert.Throws<ArgumentNullException>("fields", () => new EditedStaticDataPlanner(Strings(), null!, TypeObjects()));
        Assert.Throws<ArgumentNullException>("typeObjects", () => new EditedStaticDataPlanner(Strings(), Fields(), null!));
    }

    private static readonly ImmutableDictionary<string, ValueLayout> Constants = ImmutableDictionary<string, ValueLayout>.Empty.Add("Bytes", new(CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Bytes", true), 9, 1, []));

    private static readonly ImmutableDictionary<string, ProgramNumber> Named = ImmutableDictionary<string, ProgramNumber>.Empty.Add("Shape", new(ProgramNumberKind.TypeObject, 96));

    private CutoffFinding<EditedStaticData> Plan(PatchLedger? ledger) => new EditedStaticDataPlanner(Strings(), Fields(), TypeObjects())
        .Plan(Edited(), ledger, Plans(Program()), Last(), EditedMethodFixtures.Metadata(), WasmTarget.Wasm32);

    private IEditedStringPlanner Strings() => EmissionFixtures.Fake<IEditedStringPlanner>((_, arguments) =>
    {
        Assert.Same(Before, arguments[1]);
        return Found("strings", new EditedStrings(ImmutableDictionary<string, StringLayout>.Empty.Add("a", new(100, 1, 8)), [new(100, [1])], WithStrings));
    });

    private IEditedStaticFieldPlanner Fields() => EmissionFixtures.Fake<IEditedStaticFieldPlanner>((_, arguments) =>
    {
        Assert.Same(WithStrings, arguments[1]);
        return Found("fields", new EditedStaticFields(EditedStaticData.None.Fields.Add(Field, new(104)), [new(12, [2])], WithFields) { ConstantTypes = Constants });
    });

    private static IHeldTypeObjectFinder TypeObjects() => EmissionFixtures.Fake<IHeldTypeObjectFinder>(static (_, _) => Named);

    private CutoffFinding<T> Found<T>(string step, T value) where T : class => _blocked == step ? CutoffFinding<T>.Blocked(step) : value;
}
