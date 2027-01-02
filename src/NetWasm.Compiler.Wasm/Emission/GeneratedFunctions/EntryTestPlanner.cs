// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class EntryTestPlanner(IRuntimeImportResolver runtimeImports) : IEntryTestPlanner
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public EntryTests? Plan(RuntimeInitializationPlan initialization)
    {
        ArgumentNullException.ThrowIfNull(initialization);
        var selection = initialization.RuntimeImportSelection;
        if (!selection.IncludeEntryTests) return null;
        // A component's instantiation readies the runtime before any module initializer runs, so a ready runtime does not
        // tell that they have: each knows for itself.
        EntryStartTest? start = !initialization.ModuleInitializers.IsEmpty ? null
            : selection.IncludeStartupSnapshot ? new(_runtimeImports.Resolve(RuntimeImportSymbol.StartupSnapshotWaiting, selection), StartsWhen: true)
            : new(_runtimeImports.Resolve(RuntimeImportSymbol.IsInitialized, selection), StartsWhen: false);
        return new(start, selection.IncludeFinalization
            ? _runtimeImports.Resolve(RuntimeImportSymbol.FinalizersWaiting, selection)
            : null);
    }
}
