// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramAnalyzer(
    IEarlyCutoffPreconditions preconditions,
    IKeptProgramObstacleFinder obstacles,
    IProgramMetadataServicesFactory metadataServices,
    IKeptCompilationReader keptCompilations,
    IKeptProgramOpener programs,
    IEditedMethodCollector editedMethods,
    IUnkeptFieldFinder fields,
    IKeptStringRestorer strings,
    IEditedMethodFactsDeriver facts,
    IKeptProgramEditor editor) : IKeptProgramAnalyzer
{
    private readonly IEarlyCutoffPreconditions _preconditions = preconditions ?? throw new ArgumentNullException(nameof(preconditions));
    private readonly IKeptProgramObstacleFinder _obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));
    private readonly IProgramMetadataServicesFactory _metadataServices = metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));
    private readonly IKeptCompilationReader _keptCompilations = keptCompilations ?? throw new ArgumentNullException(nameof(keptCompilations));
    private readonly IKeptProgramOpener _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IEditedMethodCollector _editedMethods = editedMethods ?? throw new ArgumentNullException(nameof(editedMethods));
    private readonly IUnkeptFieldFinder _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IKeptStringRestorer _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IEditedMethodFactsDeriver _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IKeptProgramEditor _editor = editor ?? throw new ArgumentNullException(nameof(editor));

    public CutoffFinding<ReachableProgram> Analyze(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if ((_preconditions.Unmet(request.Inputs) ?? _obstacles.Find(request.Options)) is { } unmet) return Blocked(unmet);
        var metadata = _metadataServices.Create(request.Metadata, request.Preparation.OptimizationSettings.RelaxedSimd);
        if (!_keptCompilations.Read(request, metadata.Methods, metadata.Fields).Holds(out var kept, out var unread)) return Blocked(unread);
        using var units = kept.Units;
        // An early cutoff keeps the program as it was, so its edits are taken again.
        var edited = request.Inputs.Changes.Assemblies
            .SelectMany(assembly => assembly.ChangedBodies.Select(token => new EntityKey(new AssemblyIdentity(assembly.Name), token)))
            .Union(kept.Facts.EditedSince)
            .ToArray();
        if (!_editedMethods.Collect(request, kept, edited, metadata).Holds(out var written, out var uncollected)) return Blocked(uncollected);
        if (!written.Appended.IsEmpty) return Blocked($"{written.Appended.Keys.Min(StringComparer.Ordinal)} is new");
        if (_programs.Open(request, kept, metadata) is not { } program) return Blocked("the last compile kept no program");
        if (_fields.Find(program, written.Analyzed) is { } field) return Blocked($"{field} is new");
        // Other strings are the one thing an edit may add: a full compile lays them out, as it does the program's.
        var asKept = written with { Analyzed = _strings.Restore(request, written.Analyzed, program) };
        if (!_facts.Derive(request, kept, asKept, metadata).Holds(out var derived, out var underived)) return Blocked(underived);
        return _editor.Edit(program, derived with { Analyzed = written.Analyzed }, request.Inputs.Previous.Contributions);
    }

    private static CutoffFinding<ReachableProgram> Blocked(string obstacle) => CutoffFinding<ReachableProgram>.Blocked(obstacle);
}
