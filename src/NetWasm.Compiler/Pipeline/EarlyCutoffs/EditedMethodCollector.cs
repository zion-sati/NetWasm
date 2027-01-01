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
    IEditRoundRunner rounds,
    IChangedVirtualMethodReader overrides,
    IEnumerable<IAddedDefinitionObstacleFinder> added,
    IStaticConstructorObstacleFinder staticConstructors,
    IWrittenDispatchPlanner dispatches) : IEditedMethodCollector
{
    private readonly IRunningMethodFinder _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IRunningTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IEditedMethodAnalyzerFactory _analyzers = analyzers ?? throw new ArgumentNullException(nameof(analyzers));
    private readonly IEditRoundRunner _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IChangedVirtualMethodReader _overrides = overrides ?? throw new ArgumentNullException(nameof(overrides));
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
        if (!_running.Find(edited, kept, request, metadata).Holds(out var running, out var absent)) return CutoffFinding<WrittenMethods>.Blocked(absent);
        var round = running.ToImmutableArray();
        // An override changes what code does that is as it was.
        if (round.IsEmpty && _overrides.Read(request, metadata).IsEmpty) return new WrittenMethods(Combined([]), ImmutableDictionary<string, CompiledMethodKey>.Empty);

        if (!_types.Read(program, request).Holds(out var allocated, out var gone)) return CutoffFinding<WrittenMethods>.Blocked(gone);
        if (!_rounds.Run(round, new EditedProgram(allocated, program.DirectMethods), _analyzers.Create(request.Metadata, request.Preparation, previous), request, kept, metadata)
            .Holds(out var ran, out var stuck)) return CutoffFinding<WrittenMethods>.Blocked(stuck);
        // The first code of an assembly brings the assembly's module initializer, which runs as the program starts.
        if (ran.Added.Select(static method => method.Definition.Assembly).Distinct().Where(assembly => !program.HasCodeOf(assembly))
            .Select(static assembly => assembly.Name).FirstOrDefault() is { } unused) return CutoffFinding<WrittenMethods>.Blocked($"the edit is the first to use code of {unused}");
        var all = Combined(ran.Rounds);
        // The functions earlier edits added are none of the last full compile's.
        var earlier = (kept.Facts.PatchLedger?.Functions ?? []).Select(static function => function.Method).ToHashSet();
        var added = ran.Added.Select(static method => method.Key).ToHashSet();
        var written = all.Methods.Select(static method => CompiledMethodKey.Of(method.Method)).ToArray();
        return new WrittenMethods(all, all.Methods.Where(method => CompiledMethodKey.Of(method.Method) is var key && (added.Contains(key) || earlier.Contains(key)))
            .ToImmutableDictionary(static method => method.Method.CanonicalName, static method => CompiledMethodKey.Of(method.Method), StringComparer.Ordinal))
        {
            Dispatches = _dispatches.Plan(all, ran.Declarations, previous.Items, new(program, written.Concat(earlier).ToHashSet()), metadata),
        };
    }

    private static EditedMethods Combined(ImmutableArray<EditedMethods> rounds) => new(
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
