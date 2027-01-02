// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Tests.Units;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// An edit's rounds over a last compile whose program has the given types and methods.
internal static class RoundFixtures
{
    public static readonly EditedProgram Program = new([], new Dictionary<EntityKey, string>());

    // The code of every method is a return, and none makes an object.
    public static EditedMethodAnalysis Analysis { get; } = Making([]);

    public static EditedMethodAnalysis Making(Dictionary<EntityKey, CliTypeIdentity[]> made, IAnsweredDeclarationFinder? answers = null,
        Dictionary<EntityKey, ManagedCallSite>? calls = null) => new(new Analyzer(made, calls ?? []), answers ?? StageFixtures.Silent<IAnsweredDeclarationFinder>());

    public static EarlyCutoffRequest Request(params string[] edited) => new(EmissionFixtures.Options with { HotReloadAssemblies = [.. edited] }, EmissionFixtures.Snapshot, Preparation(),
        EarlyCutoffFixtures.Observation(CompilationInputs.Empty, CompilationInputs.Empty));

    public static KeptCompilation Kept(UnitProgramFacts? program = null, PatchLedger? ledger = null) => new(new([], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = ledger }, new(null!, null!, program ?? EditedMethodFixtures.Program()),
        new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

    public static EntityKey[][] Names(EditRounds ran) => [.. ran.Rounds.Select(static round => round.Methods.Select(static method => method.Method.Definition.Key).ToArray())];

    private sealed class Analyzer(Dictionary<EntityKey, CliTypeIdentity[]> made, Dictionary<EntityKey, ManagedCallSite> calls) : IEditedMethodAnalyzer
    {
        public EditedMethods Analyze(IReadOnlyCollection<WrittenMethod> written, EditedProgram program) => Edited([.. written.Select(method =>
        {
            var analysis = EditedMethodFixtures.Analysis(method.Constructed ?? Method(method.Definition.MetadataToken));
            return analysis with { Instructions = analysis.Instructions with { AllocatedTypes = [.. made.GetValueOrDefault(method.Definition, [])], CallSites = calls.TryGetValue(method.Definition, out var site) ? [site] : [] } };
        })]);
    }
}
