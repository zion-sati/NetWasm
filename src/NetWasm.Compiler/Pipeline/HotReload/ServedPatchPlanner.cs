// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class ServedPatchPlanner(IPatchSymbolNamePlanner names, IBaseModuleChangeCollector changes, IServedBuildIdentifier builds, IPatchTypeNamePlanner types) : IServedPatchPlanner
{
    private readonly IPatchSymbolNamePlanner _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IBaseModuleChangeCollector _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly IServedBuildIdentifier _builds = builds ?? throw new ArgumentNullException(nameof(builds));
    private readonly IPatchTypeNamePlanner _types = types ?? throw new ArgumentNullException(nameof(types));

    public CutoffFinding<ServedPatch> Plan(CompilerOptions options, KeptCompilation kept, KeptSymbolNames names, EditedMethodPatch edit, PatchLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(ledger);
        PatchSymbolNames? told = null;
        if (names.StackTraces is { } stackTraces)
        {
            ledger = ledger with { Symbols = stackTraces.Ledger };
            if (!stackTraces.Renamed.IsEmpty && (told = _names.Plan(stackTraces.Renamed, ledger.NextAddress, ledger.EndAddress, kept.Plans.Target.RuntimeImportSelection)) is null)
                return CutoffFinding<ServedPatch>.Blocked("the names of the lines the edit moved do not fit the room for edits");
        }
        if (kept.AppendedTypes is { NameReceiver: { } receiver } added)
        {
            var next = told?.Texts.Select(static text => text.Address + text.Data.Length).DefaultIfEmpty(ledger.NextAddress).Max() ?? ledger.NextAddress;
            if (_types.Plan(added.Names, receiver, next, ledger.EndAddress) is not { } named)
                return CutoffFinding<ServedPatch>.Blocked("the names of the types the edit adds do not fit the room for edits");
            told = told is null ? named : new([.. told.Calls, .. named.Calls], [.. told.Texts, .. named.Texts]);
        }
        var from = kept.Facts.IdOf(kept.Compile.Module);
        var id = _builds.Identify(from, edit, names.Renaming.BuildId);
        // The running program calls a function outside the build's own projects directly.
        if (edit.Content.Functions.Except(names.Renaming.Facts.SlottedFunctions).Any())
            return new ServedPatch(ledger) { Id = id, RestartReason = "the edit changes a function that the running app calls directly" };
        var content = edit.Content with { From = from, Names = told };
        if (names.Renaming.BuildId is { } buildId && kept.Plans.Target.ModuleData.SidecarDescriptorAddress is { } descriptor)
            content = content with { OwnData = [new(descriptor + SidecarDescriptor.BuildIdOffset, [.. buildId.To])] };
        return new ServedPatch(ledger) { Id = id, Content = content, BaseChanges = _changes.Collect(options.HotReloadBase, kept.Facts.BaseChanges, content) };
    }
}
