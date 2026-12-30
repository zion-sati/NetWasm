// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Methods 7 to 9 are static constructors.
public sealed class AppendedInitializerPlacerTests
{
    private static readonly MethodInstanceModel Ordinary = Method(0x06000003), Known = Method(0x06000007), First = Method(0x06000008), Second = Method(0x06000009);
    private static readonly AppendedInitializer Earlier = new(new(Known.Definition.Key), 5, 6, 96);
    private static readonly PatchLedger Ledger = new(101, 112, 1, 10, 12) { Initializers = [Earlier] };

    [Fact]
    public void EachNewConstructorHasAGuardAndAFunction()
    {
        Assert.True(Place(Kept(Ledger), Second, Ordinary, Known, First).Holds(out var placed, out var obstacle), obstacle);

        AppendedInitializer[] added = [new(new(First.Definition.Key), 8, 10, 104), new(new(Second.Definition.Key), 9, 11, 108)];
        Assert.Equal(Ledger with { NextAddress = 112, NextFunction = 12, Initializers = default }, placed.Facts.PatchLedger! with { Initializers = default });
        Assert.Equal([Earlier, .. added], placed.Facts.PatchLedger!.Initializers);
        Assert.Equal([3, 10, 11], placed.Facts.SlottedFunctions);
        Assert.Equal([10, 11], placed.Plans.Target.ModuleData.StaticInitializerFunctions!.Initializers.Select(static function => function.FunctionIndex));
        Assert.All(added, initializer => Assert.True(placed.Units.Answers.Get<bool>(UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(initializer.Constructor.Definition))));
    }

    [Fact]
    public void AnEditWithoutOneChangesNothing()
    {
        foreach (var (kept, written) in new[] { (Kept(Ledger), new[] { Ordinary, Known }), (Kept(null), [First]) })
        {
            Assert.True(Place(kept, written).Holds(out var placed, out _));
            Assert.Same(kept, placed);
        }
    }

    // Two instantiations have the same definition, and the program may have one of them.
    [Fact]
    public void EachInstantiationHasItsOwn()
    {
        var generic = Instantiation(0x06000008);
        AppendedInitializer had = new(new(generic.Definition.Key, "another"), 5, 6, 96), expected = new(CompiledMethodKey.Of(generic), 20, 10, 104);

        Assert.True(Place(Kept(Ledger with { Initializers = [had] }), generic).Holds(out var placed, out var obstacle), obstacle);
        Assert.Equal([had, expected], placed.Facts.PatchLedger!.Initializers);
        Assert.True(Place(placed, generic).Holds(out var again, out _));
        Assert.Same(placed, again);
    }

    [Fact]
    public void WhatStandsInTheWayIsSaid()
    {
        Assert.Equal("the program has no static constructor, and the edit adds the first one", Obstacle(Kept(Ledger, hasSome: false)));
        Assert.Equal("the room for the static data of edits is full", Obstacle(Kept(Ledger with { EndAddress = 111 })));
        Assert.Equal("the room for the functions of edits is full", Obstacle(Kept(Ledger with { EndFunction = 11 })));

        static string Obstacle(KeptCompilation kept)
        {
            Assert.False(Place(kept, First, Second).Holds(out _, out var obstacle));
            return obstacle;
        }
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (placer, kept, written) = (new AppendedInitializerPlacer(new AppendedInitializerJoiner()), Kept(Ledger), Written(Edited()));

        Assert.Throws<ArgumentNullException>("joiner", () => new AppendedInitializerPlacer(null!));
        Assert.Throws<ArgumentNullException>("kept", () => placer.Place(null!, written, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("written", () => placer.Place(kept, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => placer.Place(kept, written, null!));
    }

    private static CutoffFinding<KeptCompilation> Place(KeptCompilation kept, params MethodInstanceModel[] appended) =>
        new AppendedInitializerPlacer(new AppendedInitializerJoiner()).Place(kept, Written(Edited(), appended), EditedMethodFixtures.Metadata(methods: new Methods()));

    private static KeptCompilation Kept(PatchLedger? ledger, bool hasSome = true)
    {
        var plans = Plans(Program());
        return new(new([1], [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = ledger, SlottedFunctions = [3] }, plans with
        {
            Target = plans.Target with
            {
                FunctionIndices = plans.Target.FunctionIndices with
                {
                    DirectMethods = ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(First.Definition.Key, new(8)).Add(Second.Definition.Key, new(9)),
                    ConstructedMethods = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(Instantiation(0x06000008).CanonicalName, new(20)),
                },
                ModuleData = plans.Target.ModuleData with { StaticInitializerFunctions = hasSome ? new([], new(70, 6)) : null },
            },
        }, new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);
    }

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Ordinary, Known, First, Second }.Single(method => method.Definition.Key == key).Definition is var method && key == Ordinary.Definition.Key
                ? method
                : method with { Name = ".cctor" };
    }
}
