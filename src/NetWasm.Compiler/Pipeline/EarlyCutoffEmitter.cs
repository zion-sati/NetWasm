// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// The early cutoff: when only bodies changed and every edited method adds to the program
/// what it added before, the program's whole-program state is the last compile's, so only
/// the edited methods' code can differ. An edit of a hot-reload build may also use anything the program has, and
/// call methods it lacks, whose code joins it. Each edited method is analyzed alone, its own facts
/// (sites, by-ref effects, exception groups, root map) derived from the last compile's, and
/// it is emitted against the last compile's answers into the last compile's module. Any
/// fact that might differ from what a full compile would derive fails the cutoff.
/// </summary>
internal sealed class EarlyCutoffEmitter(
    IEarlyCutoffPreconditions preconditions,
    IProgramMetadataServicesFactory metadataServices,
    IKeptCompilationReader keptCompilations,
    IEditedMethodCollector editedMethods,
    IAppendedMethodPlacer appended,
    IKeptSymbolNamer symbolNames,
    IEditedMethodPatcher patches,
    IPatchSymbolNamePlanner patchNames,
    IEditedModuleWriter modules,
    IBuildIdReplacer buildIds) : IEarlyCutoffEmitter
{
    private readonly IEarlyCutoffPreconditions _preconditions =
        preconditions ?? throw new ArgumentNullException(nameof(preconditions));
    private readonly IProgramMetadataServicesFactory _metadataServices =
        metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));
    private readonly IKeptCompilationReader _keptCompilations =
        keptCompilations ?? throw new ArgumentNullException(nameof(keptCompilations));
    private readonly IEditedMethodCollector _editedMethods = editedMethods ?? throw new ArgumentNullException(nameof(editedMethods));
    private readonly IAppendedMethodPlacer _appended = appended ?? throw new ArgumentNullException(nameof(appended));
    private readonly IKeptSymbolNamer _symbolNames = symbolNames ?? throw new ArgumentNullException(nameof(symbolNames));
    private readonly IEditedMethodPatcher _patches = patches ?? throw new ArgumentNullException(nameof(patches));
    private readonly IPatchSymbolNamePlanner _patchNames = patchNames ?? throw new ArgumentNullException(nameof(patchNames));
    private readonly IEditedModuleWriter _modules = modules ?? throw new ArgumentNullException(nameof(modules));
    private readonly IBuildIdReplacer _buildIds = buildIds ?? throw new ArgumentNullException(nameof(buildIds));

    public EarlyCutoffEmission Emit(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_preconditions.Unmet(request.Inputs) is { } unmet) return Declined(unmet);
        var metadata = _metadataServices.Create(request.Metadata, request.Preparation.OptimizationSettings.RelaxedSimd);
        if (!_keptCompilations.Read(request, metadata.Methods, metadata.Fields).Holds(out var kept, out var unread))
            return Declined(unread);
        using var units = kept.Units;
        var edited = request.Inputs.Changes.Assemblies
            .SelectMany(assembly => assembly.ChangedBodies.Select(token => new EntityKey(new AssemblyIdentity(assembly.Name), token)))
            .ToArray();
        if (!_editedMethods.Collect(request, kept, edited, metadata).Holds(out var written, out var uncollected)) return Declined(uncollected);
        if (!_appended.Place(kept, written, metadata).Holds(out var placed, out var full)) return Declined(full);
        if (!_symbolNames.Name(request, placed, metadata.Methods, metadata.Symbols, edited, written).Holds(out var names, out var unnamed))
            return Declined(unnamed);
        if (written.Analyzed is { Methods.IsEmpty: true, Unanalyzed.IsEmpty: true })
        {
            return Served(kept, names, kept.Compile.Module, new(new Dictionary<int, byte[]>(), new([], [])) { Ledger = kept.Facts.PatchLedger }, edited,
                names.Renaming.BuildId is null
                ? "early cutoff: nothing changed\n"
                : "early cutoff: nothing changed but the lines stack traces name\n");
        }
        if (!_patches.Patch(request, placed, names.StackTraces, written, metadata).Holds(out var patch, out var unpatched))
            return Declined(unpatched);
        if (_modules.Write(kept.Compile.Module, patch) is not { } module)
            return Declined("the last compile's module cannot be patched");
        return Served(kept, names, module, patch, edited, string.Create(CultureInfo.InvariantCulture,
            $"early cutoff: patched {patch.Bodies.Count} of the last compile's functions" +
            $"{(patch.Appended.IsEmpty ? "" : $", and added {patch.Appended.Length}")}" +
            $"{(names.Renaming.BuildId is null ? "" : ", and named the lines stack traces name again")}\n"));
    }

    private EarlyCutoffEmission Served(KeptCompilation kept, KeptSymbolNames names, byte[] module, EditedMethodPatch patch,
        IReadOnlyCollection<EntityKey> edited, string account)
    {
        if (_buildIds.Replace(module, names.Renaming.BuildId, kept.Plans.Target.ModuleData.SidecarDescriptorAddress) is not { } renamed)
            return Declined("the last compile's build ID is not in its module once");
        var ledger = patch.Ledger;
        PatchSymbolNames? told = null;
        if (ledger is not null && names.StackTraces is { } stackTraces)
        {
            ledger = ledger with { Symbols = stackTraces.Ledger };
            if (!stackTraces.Renamed.IsEmpty && (told = _patchNames.Plan(stackTraces.Renamed, ledger.NextAddress, ledger.EndAddress, kept.Plans.Target.RuntimeImportSelection)) is null)
                return Declined("the names of the lines the edit moved do not fit the room for edits");
        }
        return new(renamed, patch.Bodies.Count, account)
        {
            Kept = kept.Compile,
            Facts = names.Renaming.Facts with { PatchLedger = ledger, EditedSince = [.. kept.Facts.EditedSince.Union(edited)] },
            Content = patch.Content with { From = HotReloadBuild.Identify(kept.Compile.Module), Names = told },
        };
    }

    private static EarlyCutoffEmission Declined(string reason) => EarlyCutoffEmission.Declined(reason);
}
