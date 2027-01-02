// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Each step gives what the next one needs, or the reason the edit takes a full compile.
public sealed class EditedMethodPatcherTests
{
    private static readonly ReachableMethodAnalysis Edit = EditedMethodFixtures.Analysis(Method(0x06000001));
    private static readonly StructuredExceptionGroupKey Group = new(Edit.Method.Definition.Key, null, new(0));
    private static readonly ExceptionGroupMetadata Clauses = new(104, 1, false);
    private static readonly PatchLedger Before = new(100, 200, 1, 10, 20), WithStrings = Before with { NextAddress = 104 },
        WithGroups = Before with { NextAddress = 108 };

    private static readonly ImmutableArray<EntityKey> Read = [new(App, 0x06000003)];
    private static readonly ImmutableArray<UnitMethodInstance> Targets = [new(new(App, 0x06000002), [1])];

    private string? _blocked;
    private bool _withoutLedger;
    private EditedAnswers? _planned;
    private EditedFilters _filters = new(new Dictionary<ExceptionClauseKey, int>(), null, WithStrings);
    private KeptCompilation? _emittedFor;
    private ExceptionGroupMetadata _emittedWith;

    [Theory]
    [InlineData("facts")]
    [InlineData("data")]
    [InlineData("answers")]
    [InlineData("filters")]
    [InlineData("groups")]
    [InlineData("functions")]
    public void AStepThatCannotGoOnSaysWhy(string step)
    {
        _blocked = step;

        Assert.False(Patch().Holds(out _, out var obstacle));

        Assert.Equal(step, obstacle);
    }

    // The code is emitted knowing the edit's own exception groups, and the patch has the data and the ledger both plans left.
    [Fact]
    public void ThePatchHasTheStringsAndClauseTablesTheEditAdded()
    {
        Assert.True(Patch().Holds(out var patch, out _));

        Assert.Equal([100, 104], patch.Content.Data.Select(static segment => segment.Address));
        Assert.Equal(WithGroups with { DelegateTargets = Targets, ReadMethods = Read }, patch.Ledger);
        Assert.Equal(Clauses, _emittedWith);
        Assert.Equal(new UnitLookup<ExceptionGroupMetadata>(true, Clauses), Assert.Single(_planned!.ByQuery).Value);
    }

    [Fact]
    public void ThePatchTellsOfTheTypesTheEditAdded()
    {
        var types = new AppendedTypeData([new(90, [7])], [new(3, []), new(4, [])], []);

        Assert.True(Patch(Kept() with { AppendedTypes = types }).Holds(out var patch, out _));

        Assert.Equal([90, 100, 104], patch.Content.Data.Select(static segment => segment.Address));
        Assert.Equal(types.Registrations, patch.Content.Registrations);
        Assert.True(Patch().Holds(out patch, out _));
        Assert.Empty(patch.Content.Registrations);
    }

    // A program that takes no edits has no ledger to say what a delegate may call.
    // They follow the functions that the edit adds for other reasons.
    [Theory]
    [InlineData(int.MaxValue, 40)]
    [InlineData(30, 30)]
    public void TheFunctionsOfNewFiltersFollowThoseOfItsMethods(int appendedFrom, int first)
    {
        _filters = _filters with { Added = new([], 40, 41) };

        Assert.True(Patch(Kept() with { AppendedFrom = appendedFrom }).Holds(out _, out _));

        Assert.Same(_filters.Added, _emittedFor!.AddedFilters);
        Assert.Equal(first, _emittedFor.AppendedFrom);
    }

    [Fact]
    public void WithoutALedgerThePatchHasNone()
    {
        _withoutLedger = true;

        Assert.True(Patch().Holds(out var patch, out _));

        Assert.Null(patch.Ledger);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (patcher, written, metadata) = (Patcher(), Written(Edited(Edit)), EditedMethodFixtures.Metadata());

        Assert.Throws<ArgumentNullException>("request", () => patcher.Patch(null!, Kept(), null, written, metadata));
        Assert.Throws<ArgumentNullException>("kept", () => patcher.Patch(Request(), null!, null, written, metadata));
        Assert.Throws<ArgumentNullException>("written", () => patcher.Patch(Request(), Kept(), null, null!, metadata));
        Assert.Throws<ArgumentNullException>("metadata", () => patcher.Patch(Request(), Kept(), null, written, null!));
    }

    private CutoffFinding<EditedMethodPatch> Patch() => Patch(Kept());

    private CutoffFinding<EditedMethodPatch> Patch(KeptCompilation kept) =>
        Patcher().Patch(Request(), kept, null, Written(Edited(Edit)), EditedMethodFixtures.Metadata());

    private static EarlyCutoffRequest Request() => new(EmissionFixtures.Options, EmissionFixtures.Snapshot, Preparation(), StageFixtures.Inputs);

    private static KeptCompilation Kept() => new(new([], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = Before }, Plans(Program(Edit.Method)),
        new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

    private EditedMethodPatcher Patcher() => new(
        Fake<IEditedMethodFactsDeriver>(_ => Found("facts", new EditedMethodFacts(Edited(Edit), new([]), new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty)))),
        Fake<IEditedStaticDataPlanner>(arguments =>
        {
            Assert.Same(Before, arguments[1]);
            return Found("data", EditedStaticData.None with { Added = [new DataSegment(100, [1, 0, 0, 0])], Ledger = WithStrings });
        }),
        Fake<IEditedAnswerPlanner>(_ => Found("answers", _planned = new EditedAnswers([]))),
        Fake<IEditedMethodStructurer>(static _ => new WasmMethodLoweringResult(ImmutableDictionary<EntityKey, StructuredMethod>.Empty, ImmutableDictionary<string, StructuredMethod>.Empty)),
        Fake<IEditedFilterPlacer>(arguments =>
        {
            Assert.Same(WithStrings, arguments[3]);
            return Found("filters", _filters);
        }),
        Fake<IEditedExceptionGroupPlanner>(arguments =>
        {
            Assert.Same(_filters.Numbers, arguments[4]);
            Assert.Same(WithStrings, arguments[5]);
            return Found("groups", new EditedExceptionGroups([KeyValuePair.Create(Group, Clauses)], [new DataSegment(104, [8, 0, 0, 0])], _withoutLedger ? null : WithGroups));
        }),
        Fake<IFunctionIndexResolverFactory>(static _ => null),
        Fake<IEditedRootMapPlanner>(static _ => new Dictionary<string, MethodRootMap>()),
        Fake<IEditedDelegateTargetReader>(arguments =>
        {
            Assert.Same(WithGroups, arguments[1]);
            return Targets;
        }),
        Fake<IEditedCodeReadLedger>(static arguments => ((PatchLedger)arguments[0]!) with { ReadMethods = Read }),
        Fake<IEditedFunctionEmitter>(arguments =>
        {
            Assert.True(((UnitReplay)arguments[3]!).Target.ExceptionMetadata.TryGetValue(Group, out _emittedWith));
            _emittedFor = (KeptCompilation)arguments[4]!;
            return Found("functions", new EditedMethodPatch(new Dictionary<int, byte[]>(), new([], [])));
        }));

    private CutoffFinding<T> Found<T>(string step, T value) where T : class => _blocked == step ? CutoffFinding<T>.Blocked(step) : value;

    private static T Fake<T>(Func<object?[], object?> answer) where T : class => EmissionFixtures.Fake<T>((_, arguments) => answer(arguments));
}
