// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// The early cutoff: when only bodies changed and every edited method adds to the program
/// what it added before, the program's whole-program state is the last compile's, so only
/// the edited methods' code can differ. Each edited method is analyzed alone, its own facts
/// (sites, by-ref effects, exception groups, root map) derived from the last compile's, and
/// it is emitted against the last compile's answers into the last compile's module. Any
/// fact that might differ from what a full compile would derive fails the cutoff.
/// </summary>
internal sealed class EarlyCutoffEmitter(
    IEarlyCutoffPreconditions preconditions,
    IProgramMetadataServicesFactory metadataServices,
    IKeptCompilationReader keptCompilations,
    IKeptSymbolNamer symbolNames,
    IEditedMethodPatcher patches,
    IModuleDataAppender data,
    IBuildIdReplacer buildIds) : IEarlyCutoffEmitter
{
    private readonly IEarlyCutoffPreconditions _preconditions =
        preconditions ?? throw new ArgumentNullException(nameof(preconditions));
    private readonly IProgramMetadataServicesFactory _metadataServices =
        metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));
    private readonly IKeptCompilationReader _keptCompilations =
        keptCompilations ?? throw new ArgumentNullException(nameof(keptCompilations));
    private readonly IKeptSymbolNamer _symbolNames = symbolNames ?? throw new ArgumentNullException(nameof(symbolNames));
    private readonly IEditedMethodPatcher _patches = patches ?? throw new ArgumentNullException(nameof(patches));
    private readonly IModuleDataAppender _data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly IBuildIdReplacer _buildIds = buildIds ?? throw new ArgumentNullException(nameof(buildIds));

    public EarlyCutoffEmission Emit(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_preconditions.Unmet(request.Inputs) is { } unmet) return Declined(unmet);
        var metadata = _metadataServices.Create(request.Metadata, request.Preparation.OptimizationSettings.RelaxedSimd);
        if (!_keptCompilations.Read(request, metadata.Methods, metadata.Fields).Holds(out var kept, out var unread))
            return Declined(unread);
        var edited = request.Inputs.Changes.Assemblies
            .SelectMany(assembly => assembly.ChangedBodies.Select(token => new EntityKey(new AssemblyIdentity(assembly.Name), token)))
            .ToArray();
        if (!_symbolNames.Name(request, kept, metadata.Methods, metadata.Symbols, edited).Holds(out var names, out var unnamed))
            return Declined(unnamed);
        if (edited.Length == 0)
        {
            return Served(kept, names, kept.Compile.Module, new(new Dictionary<int, byte[]>(), new([], [])) { Ledger = kept.Facts.PatchLedger }, names.Renaming.BuildId is null
                ? "early cutoff: nothing changed\n"
                : "early cutoff: nothing changed but the lines stack traces name\n");
        }
        if (!_patches.Patch(request, kept, names.StackTraces, edited, metadata).Holds(out var patch, out var unpatched))
            return Declined(unpatched);
        if (WasmCodePatcher.ReplaceBodies(kept.Compile.Module, patch.Bodies) is not { } module)
            return Declined("the last compile's module cannot be patched");
        return Served(kept, names, _data.Append(module, patch.Content.Data), patch, string.Create(CultureInfo.InvariantCulture,
            $"early cutoff: patched {patch.Bodies.Count} of the last compile's functions" +
            $"{(names.Renaming.BuildId is null ? "" : ", and named the lines stack traces name again")}\n"));
    }

    private EarlyCutoffEmission Served(KeptCompilation kept, KeptSymbolNames names, byte[] module, EditedMethodPatch patch, string account) =>
        _buildIds.Replace(module, names.Renaming.BuildId, kept.Plans.Target.ModuleData.SidecarDescriptorAddress) is { } renamed
            ? new(renamed, patch.Bodies.Count, account)
            {
                Kept = kept.Compile,
                Facts = names.Renaming.Facts with { PatchLedger = patch.Ledger },
                Content = patch.Content,
            }
            : Declined("the last compile's build ID is not in its module once");

    private static EarlyCutoffEmission Declined(string reason) => EarlyCutoffEmission.Declined(reason);
}
