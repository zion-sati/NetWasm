// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningProgramAnalysisStageTests
{
    private static readonly AnalyzedCompilation Analyzed = new(StageFixtures.Program, CodeSplittingPartition.Empty);
    private static readonly ProgramMetadata Metadata = new(EmissionFixtures.Snapshot, ValidationTestData.Symbols(), StageFixtures.Inputs);
    private static readonly FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Places =
        new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["Shop.Load"] = [new(1, "Call Fetch", "")] }.ToFrozenDictionary();

    // Only a compile for a running program has calls that wait to go on.
    [Theory]
    [InlineData(false, "the edit moves Shop.Load")]
    [InlineData(true, null)]
    public void AProgramItsWaitingCallsGoOnInHasItsPlaces(bool running, string? obstacle)
    {
        var parts = new Parts(obstacle);

        var analyzed = Stage(parts).Analyze(Run("App"), Metadata, Prepared(running));

        Assert.Same(Places, analyzed.Program.Suspensions);
        Assert.Same(Analyzed.Partition, analyzed.Partition);
        Assert.Equal(running ? 1 : 0, parts.Asked);
    }

    [Fact]
    public void AnObstacleStartsTheProgramAgain() =>
        Assert.Equal("the edit moves Shop.Load",
            Assert.Throws<RunningProgramObstacleException>(() => Stage(new("the edit moves Shop.Load")).Analyze(Run("App"), Metadata, Prepared(true))).Message);

    [Fact]
    public void AProgramNoEditTakesThePlaceOfIsLeftAlone() =>
        Assert.Same(Analyzed, Stage(new(null)).Analyze(Run(), Metadata, Prepared(false)));

    [Fact]
    public void RequiresItsArgumentsAndCollaborators()
    {
        var inner = StageFixtures.Silent<ICompilationAnalysisStage>();
        var parts = new Parts(null);
        Assert.Throws<ArgumentNullException>(() => new RunningProgramAnalysisStage(null!, parts, parts, [parts]));
        Assert.Throws<ArgumentNullException>(() => new RunningProgramAnalysisStage(inner, null!, parts, [parts]));
        Assert.Throws<ArgumentNullException>(() => new RunningProgramAnalysisStage(inner, parts, null!, [parts]));
        Assert.Throws<ArgumentNullException>(() => new RunningProgramAnalysisStage(inner, parts, parts, null!));
        Assert.Throws<ArgumentNullException>(() => Stage(parts).Analyze(null!, Metadata, Prepared(false)));
        Assert.Throws<ArgumentNullException>(() => Stage(parts).Analyze(Run(), null!, Prepared(false)));
        Assert.Throws<ArgumentNullException>(() => Stage(parts).Analyze(Run(), Metadata, null!));
    }

    private static RunningProgramAnalysisStage Stage(Parts parts) =>
        new(EmissionFixtures.Fake<ICompilationAnalysisStage>((_, _) => Analyzed), parts, parts, [parts]);

    private static CompilationRun Run(params string[] assemblies) => StageFixtures.Run(EmissionFixtures.Options with { HotReloadAssemblies = [.. assemblies] });

    private static readonly RunningProgram Running = new([1], "running", new(), null!, []);

    private static CompilationPreparation Prepared(bool running) => StageFixtures.Prepared with { Running = running ? Running : null };

    private sealed class Parts(string? obstacle) : IFieldRepositoryFactory, ISuspensionCollector, IProgramObstacleFinder
    {
        private readonly IFieldRepository _fields = ValidationTestData.Fields();

        public int Asked { get; private set; }

        public IFieldRepository Create(MetadataCompilationSnapshot snapshot)
        {
            Assert.Same(EmissionFixtures.Snapshot, snapshot);
            return _fields;
        }

        public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Collect(IEnumerable<ManagedMethodBody> methods, IReadOnlySet<string> assemblies, IFieldRepository fields)
        {
            Assert.Equal(StageFixtures.Program.Methods.Values.Concat(StageFixtures.Program.ConstructedMethods.Values), methods);
            Assert.Equal(["App"], assemblies);
            Assert.Same(_fields, fields);
            return Places;
        }

        public string? Find(RunningProgramEdit edit)
        {
            Asked++;
            Assert.Same(StageFixtures.Inputs.Previous, edit.Previous);
            Assert.Same(Running, edit.Running);
            Assert.Same(Places, edit.Program.Suspensions);
            return obstacle;
        }
    }
}
