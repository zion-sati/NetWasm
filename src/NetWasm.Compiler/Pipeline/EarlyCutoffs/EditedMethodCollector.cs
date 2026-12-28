// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedMethodCollector(
    IRunningMethodFinder running,
    IRunningTypeReader types,
    IEditedMethodAnalyzerFactory analyzers,
    IMissingMethodFinder missing,
    IEnumerable<IAddedDefinitionObstacleFinder> added,
    IStaticConstructorObstacleFinder staticConstructors,
    IWrittenDispatchPlanner dispatches) : IEditedMethodCollector
{
    private readonly IRunningMethodFinder _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IRunningTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IEditedMethodAnalyzerFactory _analyzers = analyzers ?? throw new ArgumentNullException(nameof(analyzers));
    private readonly IMissingMethodFinder _missing = missing ?? throw new ArgumentNullException(nameof(missing));
    private readonly IAddedDefinitionObstacleFinder[] _added = [.. added ?? throw new ArgumentNullException(nameof(added))];
    private readonly IStaticConstructorObstacleFinder _staticConstructors = staticConstructors ?? throw new ArgumentNullException(nameof(staticConstructors));
    private readonly IWrittenDispatchPlanner _dispatches = dispatches ?? throw new ArgumentNullException(nameof(dispatches));

    public CutoffFinding<WrittenMethods> Collect(EarlyCutoffRequest request, KeptCompilation kept, IReadOnlyCollection<EntityKey> edited,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(metadata);
        if ((_added.Select(finder => finder.Find(request, metadata)).FirstOrDefault(static found => found is not null) ??
            _staticConstructors.Find(request, kept.Facts.PatchLedger?.StaticConstructors ?? [], metadata)) is { } obstacle) return CutoffFinding<WrittenMethods>.Blocked(obstacle);
        var program = kept.Plans.Program;
        var previous = request.Inputs.Previous;
        if (!_running.Find(edited, kept, previous, metadata).Holds(out var running, out var absent)) return CutoffFinding<WrittenMethods>.Blocked(absent);
        var round = running.ToImmutableArray();
        if (round.IsEmpty) return new WrittenMethods(Combined([]), ImmutableDictionary<string, CompiledMethodKey>.Empty);

        if (!_types.Read(program, request).Holds(out var allocated, out var gone)) return CutoffFinding<WrittenMethods>.Blocked(gone);
        var reached = new EditedProgram(allocated, program.DirectMethods);
        var analyzer = _analyzers.Create(request.Metadata, request.Preparation);
        var earlier = (kept.Facts.PatchLedger?.Functions ?? []).Select(static function => function.Method).ToHashSet();
        var appended = round.Select(static method => method.Key).Where(earlier.Contains).ToHashSet();
        var found = round.Select(static method => method.Key).ToHashSet();
        var rounds = new List<EditedMethods>();
        while (!round.IsEmpty)
        {
            var analyzed = analyzer.Analyze(round, reached);
            rounds.Add(analyzed);
            round = [.. _missing.Find(analyzed, program, previous.Items, metadata).Where(method => found.Add(method.Key))];
            appended.UnionWith(round.Select(static method => method.Key));
        }
        var all = Combined(rounds);
        return new WrittenMethods(all, all.Methods.Where(method => appended.Contains(CompiledMethodKey.Of(method.Method)))
            .ToImmutableDictionary(static method => method.Method.CanonicalName, static method => CompiledMethodKey.Of(method.Method), StringComparer.Ordinal))
        {
            Dispatches = _dispatches.Plan(all, previous.Items, new(program,
                found.Concat(earlier).ToHashSet()), metadata),
        };
    }

    private static EditedMethods Combined(List<EditedMethods> rounds) => new(
        [.. rounds.SelectMany(static round => round.Methods)],
        new(rounds.SelectMany(static round => round.Sites.DispatchCallSites).ToImmutableDictionary(StringComparer.Ordinal),
            rounds.SelectMany(static round => round.Sites.TypeTestSites).ToImmutableDictionary(StringComparer.Ordinal))
        {
            // Every round's are for the same program.
            DeclarationTargets = rounds.SelectMany(static round => round.Sites.DeclarationTargets).DistinctBy(static targets => targets.Key)
                .ToImmutableDictionary(StringComparer.Ordinal),
        },
        [.. rounds.SelectMany(static round => round.Unanalyzed)])
    {
        Written = [.. rounds.SelectMany(static round => round.Written)],
        Contributions = rounds.SelectMany(static round => round.Contributions).ToImmutableDictionary(StringComparer.Ordinal),
        Undecided = [.. rounds.SelectMany(static round => round.Undecided)],
    };
}
