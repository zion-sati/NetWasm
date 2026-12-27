// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class ServedPatchPlanner(IPatchSymbolNamePlanner names, IBaseModuleChangeCollector changes) : IServedPatchPlanner
{
    private readonly IPatchSymbolNamePlanner _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IBaseModuleChangeCollector _changes = changes ?? throw new ArgumentNullException(nameof(changes));

    public CutoffFinding<ServedPatch> Plan(CompilerOptions options, KeptCompilation kept, KeptSymbolNames names, PatchContent edit, PatchLedger ledger)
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
        // The running program calls a function outside the build's own projects directly.
        if (edit.Functions.Except(names.Renaming.Facts.SlottedFunctions).Any())
            return new ServedPatch(ledger) { RestartReason = "the edit changes a function that the running app calls directly" };
        var content = edit with { From = HotReloadBuild.Identify(kept.Compile.Module), Names = told };
        if (names.Renaming.BuildId is { } buildId && kept.Plans.Target.ModuleData.SidecarDescriptorAddress is { } descriptor)
            content = content with { OwnData = [new(descriptor + SidecarDescriptor.BuildIdOffset, [.. buildId.To])] };
        return new ServedPatch(ledger) { Content = content, BaseChanges = _changes.Collect(options.HotReloadBase, kept.Facts.BaseChanges, content) };
    }
}
