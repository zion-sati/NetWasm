// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramAnalyzerTests
{
    private static readonly ReachableProgram Before = Kept((Edited, ["old"]), (Other, ["kept"]));
    private static readonly ReachableProgram After = Kept((Edited, ["new"]), (Other, ["kept"]));

    [Theory]
    [InlineData("precondition")]
    [InlineData("options")]
    [InlineData("kept")]
    [InlineData("collected")]
    [InlineData("derived")]
    [InlineData("edited")]
    public void AStepThatCannotGoOnSaysWhy(string step) => Assert.Equal(step, new Steps { Blocked = step }.Obstacle());

    [Fact]
    public void TheEditedProgramIsTheResult()
    {
        Assert.True(new Steps().Analyze().Holds(out var program, out _));
        Assert.Same(After, program);
    }

    // The kept program has the methods an early cutoff patched since as they were.
    [Fact]
    public void WhatWasEditedSinceIsAnalyzedAgain()
    {
        var steps = new Steps { EditedSince = [Other.Definition.Key, Edited.Definition.Key] };

        Assert.True(steps.Analyze().Holds(out _, out _));
        Assert.Equal([Edited.Definition.Key, Other.Definition.Key], steps.Collected);
    }

    [Fact]
    public void WhatTheKeptProgramDoesNotTellIsAnObstacle()
    {
        var field = UnkeptFieldFinderTests.Field(1);

        Assert.Equal("the last compile kept no program", new Steps { Program = null }.Obstacle());
        Assert.Equal($"{field} is new", new Steps { UnkeptField = field }.Obstacle());
        Assert.Equal($"{Other.CanonicalName} is new", new Steps { Written = EditedMethodFixtures.Written(EditedMethodFixtures.Edited(Analyzed(Other)), Other) }.Obstacle());
    }

    // The steps' answers, each held unless it is the blocked one.
    private sealed class Steps
    {
        private readonly EditedMethods _asKept = EditedMethodFixtures.Edited(Analyzed(Edited, "old"));

        public string? Blocked { get; init; }
        public WrittenMethods Written { get; init; } = EditedMethodFixtures.Written(EditedMethodFixtures.Edited(Analyzed(Edited, "new")));
        public ReachableProgram? Program { get; init; } = Before;
        public EntityKey? UnkeptField { get; init; }
        public EntityKey[] EditedSince { get; init; } = [];
        public IReadOnlyCollection<EntityKey> Collected { get; private set; } = [];

        public string? Obstacle()
        {
            Assert.False(Analyze().Holds(out _, out var obstacle));
            return obstacle;
        }

        public CutoffFinding<ReachableProgram> Analyze() => new KeptProgramAnalyzer(
            Fake<IEarlyCutoffPreconditions>(_ => Blocked == "precondition" ? Blocked : null),
            Fake<IKeptProgramObstacleFinder>(_ => Blocked == "options" ? Blocked : null),
            Fake<IProgramMetadataServicesFactory>(static _ => EditedMethodFixtures.Metadata()),
            Fake<IKeptCompilationReader>(_ => Found("kept", Requests.Kept(editedSince: EditedSince))),
            Fake<IKeptProgramOpener>(_ => Program),
            Fake<IEditedMethodCollector>(arguments =>
            {
                Collected = (IReadOnlyCollection<EntityKey>)arguments[2]!;
                return Found("collected", Written);
            }),
            Fake<IUnkeptFieldFinder>(_ => UnkeptField),
            Fake<IKeptStringRestorer>(arguments =>
            {
                Assert.Same(Written.Analyzed, arguments[1]);
                return _asKept;
            }),
            // What the edit adds is compared without its strings, and the program takes it with them.
            Fake<IEditedMethodFactsDeriver>(arguments =>
            {
                Assert.Same(_asKept, ((WrittenMethods)arguments[2]!).Analyzed);
                return Found("derived", new EditedMethodFacts(_asKept, new([]), new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty)));
            }),
            Fake<IKeptProgramEditor>(arguments =>
            {
                Assert.Same(Written.Analyzed, ((EditedMethodFacts)arguments[1]!).Analyzed);
                return Found("edited", After);
            })).Analyze(Requests.Request);

        private CutoffFinding<T> Found<T>(string step, T value) where T : class => Blocked == step ? CutoffFinding<T>.Blocked(step) : value;

        private static T Fake<T>(Func<object?[], object?> answer) where T : class => EmissionFixtures.Fake<T>((_, arguments) => answer(arguments));
    }
}
