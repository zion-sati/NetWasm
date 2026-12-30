// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The last compile's module has functions 0 to 9; an earlier edit added method 2 as function 10.
public sealed class AppendedMethodPlacerTests
{
    private static readonly MethodInstanceModel Own = Method(0x06000001);
    private static readonly MethodInstanceModel Earlier = Method(0x06000002);
    private static readonly MethodInstanceModel New = Method(0x06000003);
    private static readonly MethodInstanceModel Newer = Method(0x06000004);
    private static readonly ManagedByRefMethodEffects Effects = new([0], [], []);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEditThatAddsNoMethodLeavesTheLastCompileAsItIs(bool takesEdits)
    {
        var last = Kept(20);
        var kept = last with { Facts = last.Facts with { PatchLedger = takesEdits ? last.Facts.PatchLedger! with { Functions = [], Dispatches = [] } : null } };

        Assert.True(new AppendedMethodPlacer(new Reader()).Place(kept, Written(Edited(EditedMethodFixtures.Analysis(Own))), EditedMethodFixtures.Metadata()).Holds(out var placed, out _));
        Assert.Same(kept, placed);
        Assert.Equal(int.MaxValue, placed!.AppendedFrom);
    }

    // What it writes again may call them.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnEditThatAddsNoMethodKnowsTheFunctionsOfEarlierEdits(bool hasMethod, bool hasDispatch)
    {
        var last = Kept(20);
        var ledger = last.Facts.PatchLedger!;
        ledger = ledger with { Functions = hasMethod ? ledger.Functions : [], Dispatches = hasDispatch ? ledger.Dispatches : [] };

        Assert.True(new AppendedMethodPlacer(new Reader()).Place(last with { Facts = last.Facts with { PatchLedger = ledger } },
            Written(Edited(EditedMethodFixtures.Analysis(Own))), EditedMethodFixtures.Metadata()).Holds(out var placed, out _));
        Assert.Equal(hasMethod, placed!.Plans.Target.FunctionIndices.DirectMethods.TryGetValue(Earlier.Definition.Key, out var method) && method == new WasmFunctionIndex(10));
        Assert.Equal(hasDispatch, placed.Plans.Target.FunctionIndices.SharedVirtualDispatches.TryGetValue(Earlier.CanonicalName, out var dispatch) && dispatch == new WasmFunctionIndex(8));
        Assert.Equal((11, 11), (placed.AppendedFrom, placed.Facts.PatchLedger!.NextFunction));
        Assert.Equal([3, 10], placed.Facts.SlottedFunctions);
    }

    // A method, or a function that calls share.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFirstFunctionOfTheEditsIsPlaced(bool isMethod)
    {
        var last = Kept(20);
        var kept = last with { Facts = last.Facts with { PatchLedger = last.Facts.PatchLedger! with { Functions = [], Dispatches = [] } } };
        var written = isMethod ? Written(Edited(EditedMethodFixtures.Analysis(New)), New) : Written(Edited(EditedMethodFixtures.Analysis(Own))) with { Dispatches = [new(New, [])] };

        Assert.True(new AppendedMethodPlacer(new Reader()).Place(kept, written, EditedMethodFixtures.Metadata()).Holds(out var placed, out _));
        Assert.Equal(12, placed!.Facts.PatchLedger!.NextFunction);
    }

    // Written in any order, they are placed by token.
    [Fact]
    public void ANewMethodTakesTheNextIndexAndAnEarlierEditsKeepsItsOwn()
    {
        Assert.True(Place(Kept(20), Newer, New, Earlier).Holds(out var placed, out _));

        Assert.Equal(11, placed.AppendedFrom);
        Assert.Equal([new(new(Earlier.Definition.Key), 10), new(new(New.Definition.Key), 11), new(new(Newer.Definition.Key), 12)], placed.Facts.PatchLedger!.Functions);
        Assert.Equal((13, 20), (placed.Facts.PatchLedger.NextFunction, placed.Facts.PatchLedger.EndFunction));
        Assert.Equal([3, 10, 11, 12], placed.Facts.SlottedFunctions);
        foreach (var (method, index) in new[] { (Own, 3), (Earlier, 10), (New, 11), (Newer, 12) })
        {
            Assert.Equal(index, placed.Functions.Functions[method.CanonicalName]);
            Assert.Equal(new WasmFunctionIndex(index), placed.Plans.Target.FunctionIndices.DirectMethods[method.Definition.Key]);
            Assert.Equal(method.CanonicalName, placed.Plans.Program.DirectMethods[method.Definition.Key]);
        }
        Assert.Same(Effects, placed.Plans.Program.ByRefEffects[New.CanonicalName]);
    }

    [Fact]
    public void AnInstantiationIsPlacedByItsName()
    {
        var generic = Instantiation(0x06000003);

        Assert.True(Place(Kept(20), generic, New).Holds(out var placed, out _));

        Assert.Equal([new(new(Earlier.Definition.Key), 10), new(new(New.Definition.Key), 11), new(new(generic.Definition.Key, generic.CanonicalName), 12)],
            placed.Facts.PatchLedger!.Functions.Select(static function => function with { Instance = null }));
        // An edit of its definition writes it again.
        Assert.Equal(UnitMethodInstanceCodec.Encode(generic).Encoding, placed.Facts.PatchLedger.Functions[2].Instance);
        Assert.Equal(12, placed.Functions.Functions[generic.CanonicalName]);
        Assert.Equal(new WasmFunctionIndex(12), placed.Plans.Target.FunctionIndices.ConstructedMethods[generic.CanonicalName]);
        Assert.True(placed.Plans.Program.Has(generic.Definition.Key, generic));
        Assert.Equal(new WasmFunctionIndex(11), placed.Plans.Target.FunctionIndices.DirectMethods[New.Definition.Key]);
    }

    // After the edit's methods; one the last full compile or an earlier edit wrote keeps its place.
    [Fact]
    public void ANewDispatchFunctionTakesTheNextIndex()
    {
        var written = Written(Edited(EditedMethodFixtures.Analysis(New)), New) with { Dispatches = [new(Own, []), new(Earlier, []), new(Newer, [])] };

        Assert.True(new AppendedMethodPlacer(new Reader()).Place(Kept(13), written, EditedMethodFixtures.Metadata()).Holds(out var placed, out _));

        Assert.Equal([new("earlier", 9), new(Earlier.CanonicalName, 8), new(Newer.CanonicalName, 12)], placed!.Facts.PatchLedger!.Dispatches);
        Assert.Equal(13, placed.Facts.PatchLedger.NextFunction);
        Assert.Equal([3, 10, 11, 12], placed.Facts.SlottedFunctions);
        Assert.Equal([5, 8, 9, 12], placed.Plans.Target.FunctionIndices.SharedVirtualDispatches.Values.Select(static index => index.Value).Order());
        Assert.Equal(new WasmFunctionIndex(5), placed.Plans.Target.FunctionIndices.SharedVirtualDispatches[Own.CanonicalName]);
        // An earlier edit's method, which a dispatch function may call.
        Assert.Equal(new WasmFunctionIndex(10), placed.Plans.Target.FunctionIndices.DirectMethods[Earlier.Definition.Key]);
        Assert.False(new AppendedMethodPlacer(new Reader()).Place(Kept(12), written, EditedMethodFixtures.Metadata()).Holds(out _, out _));
    }

    [Fact]
    public void TheLastFreeIndexIsGivenAndNoMore()
    {
        Assert.True(Place(Kept(12), New).Holds(out _, out _));
        Assert.False(Place(Kept(12), New, Newer).Holds(out _, out var obstacle));
        Assert.Equal("the room for the functions of edits is full", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var placer = new AppendedMethodPlacer(new Reader());

        Assert.Throws<ArgumentNullException>("effects", () => new AppendedMethodPlacer(null!));
        Assert.Throws<ArgumentNullException>("kept", () => placer.Place(null!, Written(Edited()), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("written", () => placer.Place(Kept(20), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => placer.Place(Kept(20), Written(Edited()), null!));
    }

    private static CutoffFinding<KeptCompilation> Place(KeptCompilation kept, params MethodInstanceModel[] appended) =>
        new AppendedMethodPlacer(new Reader()).Place(kept, Written(Edited([.. appended.Select(static method => EditedMethodFixtures.Analysis(method))]), appended), EditedMethodFixtures.Metadata());

    private static KeptCompilation Kept(int end) => new(new([], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null)
        {
            SlottedFunctions = [3, 10],
            PatchLedger = new PatchLedger(0, 0, 1, 11, end) { Functions = [new(new(Earlier.Definition.Key), 10)], Dispatches = [new("earlier", 9), new(Earlier.CanonicalName, 8)] },
        },
        new(new(new(ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Own.Definition.Key, new(3)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty, ImmutableDictionary<string, WasmFunctionIndex>.Empty,
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty)
        {
            SharedVirtualDispatches = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(Own.CanonicalName, new(5)),
        }, null!, null!, null!, null!, null!, null!, null!, default, null!, null!, InstructionModulePlans.None), null!, Program(Own)),
        new(new(UnitStore.Empty), new(Last())), new(new Dictionary<string, int> { [Own.CanonicalName] = 3 }, 0));

    private sealed class Reader : IAppendedByRefEffectsReader
    {
        public ImmutableDictionary<string, ManagedByRefMethodEffects> Read(WrittenMethods written, UnitProgramFacts program,
            ProgramMetadataServices metadata) => written.Appended.ToImmutableDictionary(static method => method.Key, static _ => Effects);
    }
}
