// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The first obstacle, in the order the facts are derived, keeps the edited methods from being emitted alone.
public sealed class EditedMethodFactsDeriverTests
{
    private static readonly EditedMethods Analyzed = EditedMethodFixtures.Edited();
    private static readonly EditedFlowCalls Calls = new([]);
    private static readonly EditedByRefEffects Effects = new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty);

    [Fact]
    public void MethodsWithoutAnObstacleHaveTheirFacts()
    {
        Assert.True(Derive(null, null, null, Calls, Effects).Holds(out var facts, out _));
        Assert.Equal(new(Analyzed, Calls, Effects), facts);
    }

    [Theory]
    [InlineData("contribution", "read", "evaluation", "flow", "effects", "contribution")]
    [InlineData(null, "read", "evaluation", "flow", "effects", "read")]
    [InlineData(null, null, "evaluation", "flow", "effects", "evaluation")]
    [InlineData(null, null, null, "flow", "effects", "flow")]
    [InlineData(null, null, null, null, "effects", "effects")]
    public void TheFirstObstacleIsReported(string? contribution, string? read, string? evaluation, string? flow, string? effects, string expected)
    {
        Assert.False(Derive(contribution, read, evaluation,
            flow is null ? Calls : CutoffFinding<EditedFlowCalls>.Blocked(flow),
            effects is null ? Effects : CutoffFinding<EditedByRefEffects>.Blocked(effects)).Holds(out _, out var obstacle));
        Assert.Equal(expected, obstacle);
    }

    private static CutoffFinding<EditedMethodFacts> Derive(string? contribution, string? read, string? evaluation, CutoffFinding<EditedFlowCalls> flow,
        CutoffFinding<EditedByRefEffects> effects) =>
        new EditedMethodFactsDeriver(new Analyzer(), new Contributions(contribution), new Reads(read), new Evaluations(evaluation), new Pairer(flow),
                new Reader(effects))
            .Derive(new(null!, null!, EditedMethodFixtures.Preparation(), new("units", CompilationInputs.Empty, CompilationInputs.Empty,
                    new CompilationInputComparer(new AssemblyInputComparer()).Compare(CompilationInputs.Empty, CompilationInputs.Empty))),
                new([], new Dictionary<EntityKey, string>(), [], new Dictionary<string, ManagedByRefMethodEffects>(),
                    new Dictionary<string, ImmutableArray<string>>()), [], EditedMethodFixtures.Metadata());

    private sealed class Analyzer : IEditedMethodAnalyzer
    {
        public EditedMethods Analyze(MetadataCompilationSnapshot metadata, CompilationPreparation preparation,
            IReadOnlyCollection<EntityKey> definitions, IReadOnlyCollection<CliTypeIdentity> allocatedTypes) => Analyzed;
    }

    private sealed class Contributions(string? obstacle) : IContributionObstacleFinder
    {
        public string? Find(EditedMethods analyzed, CompilationInputObservation inputs) => obstacle;
    }

    private sealed class Reads(string? obstacle) : IFoldedReadObstacleFinder
    {
        public string? Find(EditedMethods analyzed, UnitFieldWrites? writes, ProgramMetadataServices metadata) => obstacle;
    }

    private sealed class Evaluations(string? obstacle) : IEvaluatedMethodObstacleFinder
    {
        public string? Find(EditedMethods analyzed, IReadOnlySet<EntityKey> evaluated) => obstacle;
    }

    private sealed class Pairer(CutoffFinding<EditedFlowCalls> finding) : IEditedFlowCallPairer
    {
        public CutoffFinding<EditedFlowCalls> Pair(EditedMethods analyzed,
            IReadOnlyDictionary<string, MethodContributionRecord> previous, CompilationPreparation preparation) => finding;
    }

    private sealed class Reader(CutoffFinding<EditedByRefEffects> finding) : IEditedByRefEffectsReader
    {
        public CutoffFinding<EditedByRefEffects> Read(EditedMethods analyzed, UnitProgramFacts program, ProgramMetadataServices metadata,
            IReplaceableMethodClassifier replaceable) =>
            finding;
    }
}
