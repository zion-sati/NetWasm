// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Tests.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The first obstacle, in the order the facts are derived, keeps the edited methods from being emitted alone.
public sealed class EditedMethodFactsDeriverTests
{
    private static readonly EditedMethods Analyzed = EditedMethodFixtures.Edited();
    private static readonly WrittenMethods Written = EditedMethodFixtures.Written(Analyzed);
    private static readonly KeptCompilation Kept = Requests.Kept();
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

    [Theory]
    [InlineData("contribution", "contribution")]
    [InlineData(null, "array")]
    public void AnArrayThatTheProgramLacksIsAnObstacleAfterTheItems(string? contribution, string expected)
    {
        Assert.False(Derive(contribution, "read", null, Calls, Effects, array: "array").Holds(out _, out var obstacle));
        Assert.Equal(expected, obstacle);
    }

    [Theory]
    [InlineData("array", "array")]
    [InlineData(null, "marshalled")]
    public void ATypeThatMarshalKnowsNothingAboutIsAnObstacleAfterTheArrays(string? array, string expected)
    {
        Assert.False(Derive(null, "read", null, Calls, Effects, array: array, marshalled: "marshalled").Holds(out _, out var obstacle));
        Assert.Equal(expected, obstacle);
    }

    [Fact]
    public void AModuleTheEditMayNameIsAnObstacle()
    {
        Assert.False(Derive(null, null, null, CutoffFinding<EditedFlowCalls>.Blocked("flow"), Effects, module: "module").Holds(out _, out var obstacle));
        Assert.Equal("module", obstacle);
    }

    [Fact]
    public void AWarningOfAnEditedMethodIsAnObstacle()
    {
        Assert.False(Derive(null, null, null, CutoffFinding<EditedFlowCalls>.Blocked("flow"), Effects, warning: "warned").Holds(out _, out var obstacle));
        Assert.Equal("warned", obstacle);
    }

    // Asked last of the first five, and before the flow.
    [Theory]
    [InlineData(null, "Unit.M has code only a full compile decides")]
    [InlineData("evaluation", "evaluation")]
    public void AMethodOnlyAFullCompileDecidesIsAnObstacle(string? evaluation, string expected)
    {
        var written = Written with { Analyzed = Analyzed with { Undecided = ["Unit.M", "Unit.N"] } };

        Assert.False(Derive(null, null, evaluation, CutoffFinding<EditedFlowCalls>.Blocked("flow"), Effects, written).Holds(out _, out var obstacle));
        Assert.Equal(expected, obstacle);
    }

    [Fact]
    public void NeedsTheFinderOfMarshalledTypes() =>
        Assert.Throws<ArgumentNullException>("marshalledTypes", () => new EditedMethodFactsDeriver(new Arrays(null), null!, null!, null!, null!, null!, null!, null!, null!, null!, null!));

    [Fact]
    public void NeedsTheFinderOfQueriesForHeldTypes() =>
        Assert.Throws<ArgumentNullException>("heldTypes", () => new EditedMethodFactsDeriver(new Arrays(null), new Marshalled(null), null!, null!, null!, null!, null!, null!, null!, null!, null!));

    [Fact]
    public void NeedsTheFinderOfFirstDelegates() => Assert.Throws<ArgumentNullException>("firstDelegates", () =>
        new EditedMethodFactsDeriver(new Arrays(null), new Marshalled(null), new HeldTypes(null), null!, null!, null!, null!, null!, null!, null!, null!));

    [Theory]
    [InlineData("contribution", "contribution")]
    [InlineData(null, "delegate")]
    public void AFirstDelegateIsAnObstacleAfterTheItems(string? contribution, string expected)
    {
        Assert.False(Derive(contribution, null, null, Calls, Effects, array: "array", firstDelegate: "delegate").Holds(out _, out var obstacle));
        Assert.Equal(expected, obstacle);
    }

    [Theory]
    [InlineData("read", "read")]
    [InlineData(null, "held")]
    public void AQueryForTheTypeInAFieldIsAnObstacleAfterTheReads(string? read, string expected)
    {
        Assert.False(Derive(null, read, "evaluation", Calls, Effects, heldType: "held").Holds(out _, out var obstacle));
        Assert.Equal(expected, obstacle);
    }

    private static CutoffFinding<EditedMethodFacts> Derive(string? contribution, string? read, string? evaluation, CutoffFinding<EditedFlowCalls> flow,
        CutoffFinding<EditedByRefEffects> effects, WrittenMethods? written = null, string? module = null, string? warning = null, string? array = null, string? marshalled = null, string? heldType = null, string? firstDelegate = null) =>
        new EditedMethodFactsDeriver(new Arrays(array), new Marshalled(marshalled), new HeldTypes(heldType), new FirstDelegates(firstDelegate), new Contributions(contribution, written ?? Written), new Reads(read), new Evaluations(evaluation), new Modules(module), new Warnings(warning), new Pairer(flow), new Reader(effects))
            .Derive(new(EmissionFixtures.Options, null!, EditedMethodFixtures.Preparation(), new("units", CompilationInputs.Empty, CompilationInputs.Empty,
                    new CompilationInputComparer(new AssemblyInputComparer()).Compare(CompilationInputs.Empty, CompilationInputs.Empty))),
                Kept, written ?? Written, EditedMethodFixtures.Metadata());

    private sealed class Arrays(string? obstacle) : ICreatedArrayObstacleFinder
    {
        public string? Find(EditedMethods analyzed, UnitProgramFacts program, EarlyCutoffRequest request, ProgramMetadataServices metadata) =>
            program == Kept.Plans.Program ? obstacle : "given others";
    }

    private sealed class Marshalled(string? obstacle) : IMarshalledTypeObstacleFinder
    {
        public string? Find(EditedMethods analyzed, KeptCompilation kept, ProgramMetadataServices metadata) => kept == Kept && analyzed.Methods == Analyzed.Methods ? obstacle : "given others";
    }

    private sealed class HeldTypes(string? obstacle) : IHeldTypeQueryObstacleFinder
    {
        public string? Find(EditedMethods analyzed, EarlyCutoffRequest request, ProgramMetadataServices metadata) => analyzed.Methods == Analyzed.Methods ? obstacle : "given others";
    }

    private sealed class FirstDelegates(string? obstacle) : IFirstDelegateObstacleFinder
    {
        public string? Find(EditedMethods analyzed, IRuntimeObjectLayout objects, ProgramMetadataServices metadata) =>
            analyzed.Methods == Analyzed.Methods && objects == Kept.Plans.RuntimeObjects ? obstacle : "given others";
    }

    private sealed class Contributions(string? obstacle, WrittenMethods asked) : IContributionObstacleFinder
    {
        public string? Find(WrittenMethods written, UnitProgramFacts program, CompilationInputObservation inputs,
            ProgramMetadataServices metadata) => written == asked && program == Kept.Plans.Program ? obstacle : "given others";
    }

    private sealed class Reads(string? obstacle) : IFoldedReadObstacleFinder
    {
        public string? Find(EditedMethods analyzed, UnitFieldWrites? writes, ProgramMetadataServices metadata) => obstacle;
    }

    private sealed class Evaluations(string? obstacle) : IEvaluatedMethodObstacleFinder
    {
        public string? Find(EditedMethods analyzed, IReadOnlySet<EntityKey> evaluated) => obstacle;
    }

    private sealed class Modules(string? obstacle) : IModuleImportObstacleFinder
    {
        public string? Find(EditedMethods analyzed, ImmutableArray<string> namingMethods) =>
            namingMethods == Kept.Facts.ModuleNamingMethods ? obstacle : "given others";
    }

    private sealed class Warnings(string? obstacle) : IWarningObstacleFinder
    {
        public string? Find(EditedMethods analyzed, ImmutableArray<ProgramWarning> kept, CompilationInputChanges changes, ISymbolFormatter symbols, CompilationPreparation preparation) =>
            kept == Kept.Facts.Warnings ? obstacle : "given others";
    }

    private sealed class Pairer(CutoffFinding<EditedFlowCalls> finding) : IEditedFlowCallPairer
    {
        public CutoffFinding<EditedFlowCalls> Pair(EditedMethods analyzed,
            IReadOnlyDictionary<string, MethodContributionRecord> previous, CompilationPreparation preparation) => finding;
    }

    private sealed class Reader(CutoffFinding<EditedByRefEffects> finding) : IEditedByRefEffectsReader
    {
        public CutoffFinding<EditedByRefEffects> Read(WrittenMethods written, UnitProgramFacts program, ProgramMetadataServices metadata,
            IReplaceableMethodClassifier replaceable) =>
            finding;
    }
}
