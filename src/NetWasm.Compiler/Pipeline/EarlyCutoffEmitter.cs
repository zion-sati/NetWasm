// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RemainingTypes;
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
    IRemainingTypeJoiner remaining,
    IProgramMetadataServicesFactory metadataServices,
    IRemovedMemberObstacleFinder removedMembers,
    ILookedUpMemberObstacleFinder lookedUpMembers,
    IWrittenLookupPlacer writtenLookups,
    IKeptCompilationReader keptCompilations,
    IGivenStaticConstructorJoiner givenConstructors,
    IEditedMethodCollector editedMethods,
    IAppendedMethodPlacer appended,
    IWrittenCasePlacer writtenCases,
    IAppendedInitializerPlacer appendedInitializers,
    IAppendedTypePlacer appendedTypes,
    IKeptSymbolNamer symbolNames,
    IEditedMethodPatcher patches,
    IServedPatchPlanner servedPatches,
    IEditedModuleWriter modules,
    IRuntimeFeatureObstacleFinder runtimeFeatures,
    IBuildIdReplacer buildIds,
    ISuspensionCollector suspensions,
    IEditedMethodDescriber describer) : IEarlyCutoffEmitter
{
    private const string NoRoom = "the running app has no room left for more edits";

    private readonly IEarlyCutoffPreconditions _preconditions =
        preconditions ?? throw new ArgumentNullException(nameof(preconditions));
    private readonly IRemainingTypeJoiner _remaining = remaining ?? throw new ArgumentNullException(nameof(remaining));
    private readonly IProgramMetadataServicesFactory _metadataServices =
        metadataServices ?? throw new ArgumentNullException(nameof(metadataServices));
    private readonly IRemovedMemberObstacleFinder _removedMembers = removedMembers ?? throw new ArgumentNullException(nameof(removedMembers));
    private readonly ILookedUpMemberObstacleFinder _lookedUpMembers = lookedUpMembers ?? throw new ArgumentNullException(nameof(lookedUpMembers));
    private readonly IWrittenLookupPlacer _writtenLookups = writtenLookups ?? throw new ArgumentNullException(nameof(writtenLookups));
    private readonly IKeptCompilationReader _keptCompilations =
        keptCompilations ?? throw new ArgumentNullException(nameof(keptCompilations));
    private readonly IGivenStaticConstructorJoiner _givenConstructors = givenConstructors ?? throw new ArgumentNullException(nameof(givenConstructors));
    private readonly IEditedMethodCollector _editedMethods = editedMethods ?? throw new ArgumentNullException(nameof(editedMethods));
    private readonly IAppendedMethodPlacer _appended = appended ?? throw new ArgumentNullException(nameof(appended));
    private readonly IWrittenCasePlacer _writtenCases = writtenCases ?? throw new ArgumentNullException(nameof(writtenCases));
    private readonly IAppendedInitializerPlacer _appendedInitializers = appendedInitializers ?? throw new ArgumentNullException(nameof(appendedInitializers));
    private readonly IAppendedTypePlacer _appendedTypes = appendedTypes ?? throw new ArgumentNullException(nameof(appendedTypes));
    private readonly IKeptSymbolNamer _symbolNames = symbolNames ?? throw new ArgumentNullException(nameof(symbolNames));
    private readonly IEditedMethodPatcher _patches = patches ?? throw new ArgumentNullException(nameof(patches));
    private readonly IServedPatchPlanner _servedPatches = servedPatches ?? throw new ArgumentNullException(nameof(servedPatches));
    private readonly IEditedModuleWriter _modules = modules ?? throw new ArgumentNullException(nameof(modules));
    private readonly IRuntimeFeatureObstacleFinder _runtimeFeatures = runtimeFeatures ?? throw new ArgumentNullException(nameof(runtimeFeatures));
    private readonly IBuildIdReplacer _buildIds = buildIds ?? throw new ArgumentNullException(nameof(buildIds));
    private readonly ISuspensionCollector _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));
    private readonly IEditedMethodDescriber _describer = describer ?? throw new ArgumentNullException(nameof(describer));

    public EarlyCutoffEmission Emit(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_preconditions.Unmet(request.Inputs) is { } unmet) return Declined(unmet, "it changes more than the code of methods");
        // The running program keeps the objects of a type that an edit took away, and what they do.
        request = request with { Metadata = _remaining.Join(request.Metadata, request.Inputs.Current) };
        var metadata = _metadataServices.Create(request.Metadata, request.Preparation.OptimizationSettings.RelaxedSimd);
        if (_removedMembers.Find(request, metadata) is { } shown) return Declined(shown, shown);
        if (!_keptCompilations.Read(request, metadata.Methods, metadata.Fields).Holds(out var kept, out var unread))
            return Declined(unread, "the last build left nothing that an edit can start from");
        using var units = kept.Units;
        kept = _givenConstructors.Join(kept, request, metadata);
        if (_lookedUpMembers.Find(request, kept, metadata) is { } answered) return Declined(answered, answered);
        var edited = request.Inputs.Changes.Assemblies
            .SelectMany(assembly => assembly.ChangedBodies.Select(token => new EntityKey(new AssemblyIdentity(assembly.Name), token)))
            .ToArray();
        if (!_editedMethods.Collect(request, kept, edited, metadata).Holds(out var written, out var uncollected)) return Declined(uncollected, $"{_describer.Describe(edited, metadata)} needs something that the running app was built without");
        if (!_appended.Place(_writtenLookups.Place(kept, written), written, metadata).Holds(out var placed, out var full)) return Declined(full, NoRoom);
        if (!_appendedInitializers.Place(_writtenCases.Place(placed, written, metadata), written, metadata).Holds(out placed, out full)) return Declined(full, NoRoom);
        if (!_appendedTypes.Place(request, placed, written, metadata).Holds(out placed, out var unadded)) return Declined(unadded, $"{_describer.Describe(edited, metadata)} adds a type that the running app has no place for");
        if (!_symbolNames.Name(request, placed, metadata.Methods, metadata.Symbols, edited, written).Holds(out var names, out var unnamed))
            return Declined(unnamed, $"{_describer.Describe(edited, metadata)} moves lines that stack traces show");
        if (written is { Analyzed: { Methods.IsEmpty: true, Unanalyzed.IsEmpty: true }, Dispatches.IsEmpty: true } && placed.AppendedTypes is null)
        {
            return Served(request.Options, kept, names, kept.Compile.Module, new(new Dictionary<int, byte[]>(), new([], [])) { Ledger = kept.Facts.PatchLedger }, edited,
                names.Renaming.BuildId is null
                ? "early cutoff: nothing changed\n"
                : "early cutoff: nothing changed but the lines stack traces name\n");
        }
        if (!_patches.Patch(request, placed, names.StackTraces, written, metadata).Holds(out var patch, out var unpatched))
            return Declined(unpatched, $"{_describer.Describe(edited, metadata)} may change what other code of the app relies on");
        if (_modules.Write(kept.Compile.Module, patch) is not { } module)
            return Declined("the last compile's module cannot be patched", "the last build cannot be changed in place");
        if (_runtimeFeatures.Find(placed, patch) is { } unlinked) return Declined(unlinked, $"{_describer.Describe(edited, metadata)} needs other parts of the runtime than the app was built with");
        return Served(request.Options, placed, names, module, patch, edited, string.Create(CultureInfo.InvariantCulture,
            $"early cutoff: patched {patch.Bodies.Count} of the last compile's functions" +
            $"{(patch.Appended.IsEmpty ? "" : $", and added {patch.Appended.Length}")}" +
            $"{(names.Renaming.BuildId is null ? "" : ", and named the lines stack traces name again")}\n")) with
        {
            Suspensions = _suspensions.Collect(written.Analyzed.Methods.Select(static method => method.Body), request.Options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal), metadata.Fields),
        };
    }

    private EarlyCutoffEmission Served(CompilerOptions options, KeptCompilation kept, KeptSymbolNames names, byte[] module, EditedMethodPatch patch,
        IReadOnlyCollection<EntityKey> edited, string account)
    {
        if (!_buildIds.Replace(module, names.Renaming.BuildId, kept.Plans.Target.ModuleData.SidecarDescriptorAddress))
            return Declined("the last compile's build ID is not in its module", "the last build cannot be changed in place");
        ServedPatch? served = null;
        if (patch.Ledger is { } ledger && !_servedPatches.Plan(options, kept, names, patch, ledger).Holds(out served, out var unserved)) return Declined(unserved, NoRoom);
        return new(module, patch.Bodies.Count, account)
        {
            Kept = kept.Compile,
            Facts = names.Renaming.Facts with
            {
                PatchLedger = served?.Ledger,
                HotReloadId = served?.Id,
                BaseChanges = served?.BaseChanges,
                EditedSince = [.. kept.Facts.EditedSince.Union(edited)],
            },
            Content = served?.Content,
            RestartReason = served?.RestartReason,
        };
    }

    private static EarlyCutoffEmission Declined(string reason, string wholeCompileReason) => EarlyCutoffEmission.Declined(reason, wholeCompileReason);
}
