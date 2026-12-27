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
    private static readonly PatchContent Content = new([3], []);
    private static readonly ServedPatch Served = new(Ledger with { NextAddress = 120 })
    {
        Id = "next",
        Content = Content with { From = "before" },
        RestartReason = "again",
        BaseChanges = new("base", [3], [], null),
    };

    [Theory]
    [InlineData("precondition")]
    [InlineData("kept")]
    [InlineData("collected")]
    [InlineData("placed")]
    [InlineData("named")]
    [InlineData("patched")]
    [InlineData("served")]
    public void AStepThatCannotGoOnSaysWhy(string step) =>
        Assert.Equal($"early cutoff: declined ({step})\n", new Steps { Blocked = step }.Emit().Account);

    [Fact]
    public void WhatTheModuleCannotTakeIsAFullCompile()
    {
        Assert.Equal("early cutoff: declined (the last compile's module cannot be patched)\n", new Steps { Module = null }.Emit().Account);
        Assert.Equal("early cutoff: declined (the last compile's build ID is not in its module once)\n", new Steps { Identified = null }.Emit().Account);
    }

    [Fact]
    public void ThePatchedModuleIsServedWithWhatItIsToARunningProgram()
    {
        var emission = new Steps().Emit();

        Assert.Same(Renamed, emission.Module);
        Assert.Equal("early cutoff: patched 1 of the last compile's functions, and added 1\n", emission.Account);
        Assert.Equal(1, emission.Patched);
        Assert.Same(Served.Ledger, emission.Facts!.PatchLedger);
        Assert.Equal("next", emission.Facts.HotReloadId);
        Assert.Same(Served.BaseChanges, emission.Facts.BaseChanges);
        Assert.Same(Served.Content, emission.Content);
        Assert.Equal("again", emission.RestartReason);
    }

    // Only a hot-reload build leaves room for what edits add.
    [Fact]
    public void AnotherBuildHasNoPatch()
    {
        var emission = new Steps { Room = null, Blocked = "served" }.Emit();

        Assert.Same(Renamed, emission.Module);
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
        public string? Blocked { get; init; }
        public WrittenMethods Written { get; init; } = Written(Edited(EditedMethodFixtures.Analysis(Edit)));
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
            Fake<IKeptSymbolNamer>(_ => Found("named", new KeptSymbolNames(new(Kept.Facts, BuildId), null))),
            Fake<IEditedMethodPatcher>(_ => Found("patched", new EditedMethodPatch(new Dictionary<int, byte[]> { [0] = [0x0b] }, Content)
            { Appended = [new([0x60, 0, 0], [0x0b])], Ledger = Room })),
            Fake<IServedPatchPlanner>(arguments =>
            {
                Assert.Same(EmissionFixtures.Options, arguments[0]);
                if (Written.Analyzed.Methods.IsEmpty) Assert.Empty(((EditedMethodPatch)arguments[3]!).Content.Functions);
                else Assert.Same(Content, ((EditedMethodPatch)arguments[3]!).Content);
                Assert.Same(Ledger, arguments[4]);
                return Found("served", Served);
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
