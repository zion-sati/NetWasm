// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata.Inputs;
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
    private static readonly byte[] Running = [1], Patched = [2], Renamed = [3];
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20);
    private static readonly PatchSymbolLedger Symbols = new(9, []);
    private static readonly PatchSymbolNames Names = new([], []);

    [Theory]
    [InlineData("precondition")]
    [InlineData("kept")]
    [InlineData("collected")]
    [InlineData("placed")]
    [InlineData("named")]
    [InlineData("patched")]
    public void AStepThatCannotGoOnSaysWhy(string step) =>
        Assert.Equal($"early cutoff: declined ({step})\n", new Steps { Blocked = step }.Emit().Account);

    [Fact]
    public void WhatTheModuleCannotTakeIsAFullCompile()
    {
        Assert.Equal("early cutoff: declined (the last compile's module cannot be patched)\n", new Steps { Module = null }.Emit().Account);
        Assert.Equal("early cutoff: declined (the last compile's build ID is not in its module once)\n", new Steps { Identified = null }.Emit().Account);
        Assert.Equal("early cutoff: declined (the names of the lines the edit moved do not fit the room for edits)\n",
            new Steps { StackTraces = Moved, Told = null }.Emit().Account);
    }

    [Fact]
    public void ThePatchedModuleIsServedWithWhatTheEditAdded()
    {
        var emission = new Steps { StackTraces = Moved }.Emit();

        Assert.Same(Renamed, emission.Module);
        Assert.Equal("early cutoff: patched 1 of the last compile's functions, and added 1\n", emission.Account);
        Assert.Equal(1, emission.Patched);
        Assert.Equal(Ledger with { Symbols = Symbols }, emission.Facts!.PatchLedger);
        Assert.Same(Names, emission.Content!.Names);
        Assert.Equal(HotReloadBuild.Identify(Running), emission.Content.From);
    }

    // The running program is told only the names it lacks, and a program that takes no edits is told none.
    [Fact]
    public void OnlyNewNamesAreTold()
    {
        var unmoved = new Steps { StackTraces = Moved with { Renamed = [] }, Told = null }.Emit();
        Assert.Null(unmoved.Content!.Names);
        Assert.Same(Symbols, unmoved.Facts!.PatchLedger!.Symbols);

        var ordinary = new Steps { StackTraces = Moved, Told = null, Room = null }.Emit();
        Assert.Null(ordinary.Content!.Names);
        Assert.Null(ordinary.Facts!.PatchLedger);

        Assert.Equal(Ledger, new Steps().Emit().Facts!.PatchLedger);
    }

    [Fact]
    public void AnEditThatWritesNoMethodServesTheLastModule()
    {
        var emission = new Steps { Written = Written(Edited()) }.Emit();
        Assert.Equal("early cutoff: nothing changed\n", emission.Account);
        Assert.Equal(0, emission.Patched);

        var identified = new BuildIdChange([1], [2]);
        Assert.Equal("early cutoff: nothing changed but the lines stack traces name\n", new Steps { Written = Written(Edited()), BuildId = identified }.Emit().Account);
        Assert.Equal("early cutoff: patched 1 of the last compile's functions, and added 1, and named the lines stack traces name again\n",
            new Steps { BuildId = identified }.Emit().Account);
    }

    [Fact]
    public void NeedsARequest() => Assert.Throws<ArgumentNullException>("request", () => new Steps().Emitter().Emit(null!));

    private static EarlyCutoffStackTraces Moved => new([], ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty)
    {
        Renamed = [new(5, "Unit::M6000001 in a.cs:line 4")],
        Ledger = Symbols,
    };

    // The steps' answers, each held unless it is the blocked one.
    private sealed class Steps
    {
        public string? Blocked { get; init; }
        public WrittenMethods Written { get; init; } = Written(Edited(EditedMethodFixtures.Analysis(Edit)));
        public EarlyCutoffStackTraces? StackTraces { get; init; }
        public PatchSymbolNames? Told { get; init; } = Names;
        public PatchLedger? Room { get; init; } = Ledger;
        public BuildIdChange? BuildId { get; init; }
        public byte[]? Module { get; init; } = Patched;
        public byte[]? Identified { get; init; } = Renamed;

        private KeptCompilation Kept => new(new(Running, [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = Room },
            EditedMethodFixtures.Plans(Program(Edit)), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

        public EarlyCutoffEmission Emit() => Emitter().Emit(new(EmissionFixtures.Options, EmissionFixtures.Snapshot, Preparation(),
            StageFixtures.Inputs with { Changes = new([new("App", AssemblyInputChange.BodiesChanged, [Edit.Definition.Key.MetadataToken])], 0) }));

        public EarlyCutoffEmitter Emitter() => new(
            Fake<IEarlyCutoffPreconditions>(_ => Blocked == "precondition" ? Blocked : null),
            Fake<IProgramMetadataServicesFactory>(static _ => EditedMethodFixtures.Metadata()),
            Fake<IKeptCompilationReader>(_ => Found("kept", Kept)),
            Fake<IEditedMethodCollector>(arguments =>
            {
                Assert.Equal([Edit.Definition.Key], (IReadOnlyCollection<EntityKey>)arguments[2]!);
                return Found("collected", Written);
            }),
            Fake<IAppendedMethodPlacer>(_ => Found("placed", Kept)),
            Fake<IKeptSymbolNamer>(_ => Found("named", new KeptSymbolNames(new(Kept.Facts, BuildId), StackTraces))),
            Fake<IEditedMethodPatcher>(_ => Found("patched", new EditedMethodPatch(new Dictionary<int, byte[]> { [0] = [0x0b] }, new([3], []))
            { Appended = [new([0x60, 0, 0], [0x0b])], Ledger = Room })),
            Fake<IPatchSymbolNamePlanner>(arguments =>
            {
                Assert.Equal((100, 200), (arguments[1], arguments[2]));
                return Told;
            }),
            Fake<IEditedModuleWriter>(_ => Module),
            Fake<IBuildIdReplacer>(arguments =>
            {
                Assert.Equal(42, arguments[2]);
                return Identified;
            }));

        private CutoffFinding<T> Found<T>(string step, T value) where T : class => Blocked == step ? CutoffFinding<T>.Blocked(step) : value;

        private static T Fake<T>(Func<object?[], object?> answer) where T : class => EmissionFixtures.Fake<T>((_, arguments) => answer(arguments));
    }
}
