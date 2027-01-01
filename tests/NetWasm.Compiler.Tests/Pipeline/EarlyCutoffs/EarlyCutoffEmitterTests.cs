// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.RemainingTypes;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Each step gives what the next one needs, or the reason the edit takes a full compile.
public sealed class EarlyCutoffEmitterTests
{
    private static readonly MethodInstanceModel Edit = Method(0x06000001);
    private static readonly byte[] Running = [1], Patched = [2];
    // The program with the types that are gone and that it still has objects of.
    private static readonly MetadataCompilationSnapshot Joined = EmissionFixtures.Snapshot with { };
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20);
    private static readonly FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Places =
        new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["App::Added"] = [new(1, "yield", "")] }.ToFrozenDictionary();
    private static readonly PatchContent Content = new([3], []);
    private static readonly ServedPatch Served = new(Ledger with { NextAddress = 120 })
    {
        Id = "next",
        Content = Content with { From = "before" },
        RestartReason = "again",
        BaseChanges = new("base", [3], [], null),
    };

    [Theory]
    [InlineData("precondition", "it changes more than the code of methods")]
    [InlineData("answered", "answered")]
    [InlineData("kept", "the last build left nothing that an edit can start from")]
    [InlineData("collected", "the edit of Show needs something that the running app was built without")]
    [InlineData("placed", "the running app has no room left for more edits")]
    [InlineData("initialized", "the running app has no room left for more edits")]
    [InlineData("typed", "the edit of Show adds a type that the running app has no place for")]
    [InlineData("named", "the edit of Show moves lines that stack traces show")]
    [InlineData("patched", "the edit of Show may change what other code of the app relies on")]
    [InlineData("unlinked", "the edit of Show needs other parts of the runtime than the app was built with")]
    [InlineData("served", "the running app has no room left for more edits")]
    public void AStepThatCannotGoOnSaysWhy(string step, string told)
    {
        var emission = new Steps { Blocked = step }.Emit();

        Assert.Equal((null, $"early cutoff: declined ({step})\n", told), (emission.Module, emission.Account, emission.WholeCompileReason));
    }

    [Fact]
    public void WhatTheModuleCannotTakeIsAFullCompile()
    {
        var (unwritten, unidentified) = (new Steps { Module = null }.Emit(), new Steps { Identified = false }.Emit());

        Assert.Equal("early cutoff: declined (the last compile's module cannot be patched)\n", unwritten.Account);
        Assert.Equal("early cutoff: declined (the last compile's build ID is not in its module)\n", unidentified.Account);
        Assert.All([unwritten, unidentified], static emission => Assert.Equal("the last build cannot be changed in place", emission.WholeCompileReason));
    }

    [Fact]
    public void ThePatchedModuleIsServedWithWhatItIsToARunningProgram()
    {
        var emission = new Steps().Emit();

        Assert.Same(Patched, emission.Module);
        Assert.Equal("early cutoff: patched 1 of the last compile's functions, and added 1\n", emission.Account);
        Assert.Equal(1, emission.Patched);
        Assert.Same(Served.Ledger, emission.Facts!.PatchLedger);
        Assert.Equal("next", emission.Facts.HotReloadId);
        Assert.Same(Served.BaseChanges, emission.Facts.BaseChanges);
        Assert.Same(Served.Content, emission.Content);
        Assert.Equal("again", emission.RestartReason);
        Assert.Same(Places, emission.Suspensions);
        // The functions of its filters have slots from now on.
        Assert.Equal([17], emission.Facts.SlottedFunctions);
    }

    // Only a hot-reload build leaves room for what edits add.
    [Fact]
    public void AnotherBuildHasNoPatch()
    {
        var emission = new Steps { Room = null, Blocked = "served" }.Emit();

        Assert.Same(Patched, emission.Module);
        Assert.Null(emission.Facts!.PatchLedger);
        Assert.Null(emission.Facts.BaseChanges);
        Assert.Null(emission.Content);
        Assert.Null(emission.RestartReason);
    }

    [Fact]
    public void AnEditThatWritesNoMethodServesTheLastModule()
    {
        var emission = new Steps { Written = Written(Edited()) }.Emit();
        Assert.Equal("early cutoff: nothing changed\n", emission.Account);
        Assert.Equal(0, emission.Patched);

        // An override changed what a call finds, and no method.
        Assert.StartsWith("early cutoff: patched 1", new Steps { Written = Written(Edited()) with { Dispatches = [new(EditedMethodFixtures.Method(0x06000007), [])] } }.Emit().Account, StringComparison.Ordinal);

        // The class that it took away was named in the type table.
        Assert.Equal("early cutoff: patched 1 of the last compile's functions, and added 1\n", new Steps { Written = Written(Edited()), Marks = new([new(300, [1])], [], []) }.Emit().Account);

        var identified = new BuildIdChange([1], [2]);
        Assert.Equal("early cutoff: nothing changed but the lines stack traces name\n", new Steps { Written = Written(Edited()), BuildId = identified }.Emit().Account);
        Assert.Equal("early cutoff: patched 1 of the last compile's functions, and added 1, and named the lines stack traces name again\n",
            new Steps { BuildId = identified }.Emit().Account);
    }

    [Fact]
    public void NeedsARequest() => Assert.Throws<ArgumentNullException>("request", () => new Steps().Emitter().Emit(null!));

    // The steps' answers, each held unless it is the blocked one.
    private sealed class Steps
    {
        private ImmutableArray<int> _slotted = [];

        public string? Blocked { get; init; }
        public WrittenMethods Written { get; init; } = Written(Edited(EditedMethodFixtures.Analysis(Edit)));
        public PatchLedger? Room { get; init; } = Ledger;
        public BuildIdChange? BuildId { get; init; }
        public byte[]? Module { get; init; } = Patched;
        public bool Identified { get; init; } = true;
        public AppendedTypeData? Marks { get; init; }

        private KeptCompilation Kept => new(new(Running, [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = Room },
            EditedMethodFixtures.Plans(Program(Edit)), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

        // With what the edit's code looks up.
        private KeptCompilation Noted => field ??= Kept;

        public EarlyCutoffEmission Emit() => Emitter().Emit(new(EmissionFixtures.Options, EmissionFixtures.Snapshot, Preparation(),
            StageFixtures.Inputs with { Changes = new([new("App", AssemblyInputChange.BodiesChanged, [Edit.Definition.Key.MetadataToken])], 0) }));

        private KeptCompilation? _kept, _placed;

        public EarlyCutoffEmitter Emitter() => new(
            Fake<IEarlyCutoffPreconditions>(_ => Blocked == "precondition" ? Blocked : null),
            Fake<IRemainingTypeJoiner>(static arguments =>
            {
                Assert.Same(EmissionFixtures.Snapshot, arguments[0]);
                Assert.Same(StageFixtures.Inputs.Current, arguments[1]);
                return Joined;
            }),
            Fake<IProgramMetadataServicesFactory>(static arguments =>
            {
                Assert.Same(Joined, arguments[0]);
                return EditedMethodFixtures.Metadata();
            }),
            Fake<ILookedUpMemberObstacleFinder>(_ => Blocked == "answered" ? Blocked : null),
            Fake<IWrittenLookupPlacer>(arguments =>
            {
                Assert.Same(Written, arguments[1]);
                return Noted;
            }),
            Fake<IKeptCompilationReader>(_ => Found("kept", Kept)),
            Fake<IGivenStaticConstructorJoiner>(_ => _kept = Kept),
            Fake<IEditedMethodCollector>(arguments =>
            {
                Assert.Same(_kept, arguments[1]);
                Assert.Equal([Edit.Definition.Key], (IReadOnlyCollection<EntityKey>)arguments[2]!);
                return Found("collected", Written);
            }),
            Fake<IAppendedMethodPlacer>(arguments =>
            {
                Assert.Same(Noted, arguments[0]);
                return Found("placed", Kept);
            }),
            Fake<IWrittenCasePlacer>(static arguments => arguments[0]),
            Fake<IAppendedInitializerPlacer>(_ => Found("initialized", Kept)),
            Fake<IAppendedTypePlacer>(_ => Found("typed", _placed = Kept with { AppendedTypes = Marks })),
            Fake<IKeptSymbolNamer>(_ => Found("named", new KeptSymbolNames(new(Kept.Facts, BuildId), null))),
            Fake<IEditedMethodPatcher>(_ => Found("patched", new EditedMethodPatch(new Dictionary<int, byte[]> { [0] = [0x0b] }, Content)
            { Appended = [new([0x60, 0, 0], [0x0b])], Slotted = [17], Ledger = Room })),
            Fake<IServedPatchPlanner>(arguments =>
            {
                Assert.Same(EmissionFixtures.Options, arguments[0]);
                _slotted = ((KeptSymbolNames)arguments[2]!).Renaming.Facts.SlottedFunctions;
                if (Written.Analyzed.Methods.IsEmpty && Written.Dispatches.IsEmpty && Marks is null)
                {
                    Assert.Same(_kept, arguments[1]);
                    Assert.Empty(((EditedMethodPatch)arguments[3]!).Content.Functions);
                }
                else
                {
                    // With what the edit adds, not as the last compile left it.
                    Assert.Same(_placed, arguments[1]);
                    Assert.Same(Content, ((EditedMethodPatch)arguments[3]!).Content);
                }
                Assert.Same(Ledger, arguments[4]);
                return Found("served", Served);
            }),
            Fake<IEditedModuleWriter>(_ => Module),
            Fake<IRuntimeFeatureObstacleFinder>(arguments =>
            {
                Assert.Same(_placed, arguments[0]);
                return Blocked == "unlinked" ? Blocked : null;
            }),
            Fake<IBuildIdReplacer>(arguments =>
            {
                Assert.Equal(42, arguments[2]);
                return Identified;
            }),
            Fake<ISuspensionCollector>(arguments =>
            {
                Assert.Equal(Written.Analyzed.Methods.Select(static method => method.Body), (IEnumerable<ManagedMethodBody>)arguments[0]!);
                Assert.Equal(EmissionFixtures.Options.HotReloadAssemblies.Order(), ((IReadOnlySet<string>)arguments[1]!).Order());
                return Places;
            }),
            Fake<IEditedMethodDescriber>(arguments =>
            {
                Assert.Equal([Edit.Definition.Key], (IReadOnlyCollection<EntityKey>)arguments[0]!);
                return "the edit of Show";
            }));

        private CutoffFinding<T> Found<T>(string step, T value) where T : class => Blocked == step ? CutoffFinding<T>.Blocked(step) : value;

        private static T Fake<T>(Func<object?[], object?> answer) where T : class => EmissionFixtures.Fake<T>((_, arguments) => answer(arguments));
    }
}
