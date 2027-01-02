// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Exports the function the build evaluates, which is also how the link step knows that the module wants a snapshot.
internal sealed class StartupSnapshotExportAppender(IManagedBoundaryPlanBuilder boundaries) : IStartupSnapshotExportAppender
{
    private readonly IManagedBoundaryPlanBuilder _boundaries = boundaries ?? throw new ArgumentNullException(nameof(boundaries));

    public void Append(
        ICollection<WasmExport> exports,
        ICollection<ManagedBoundaryPlanEntry> boundaryEntries,
        IReadOnlyList<WasmFunctionDefinition> functions,
        int importCount,
        RuntimeInitializationPlan initialization,
        WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(exports);
        ArgumentNullException.ThrowIfNull(boundaryEntries);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(initialization);
        if (initialization.StartupSnapshotFunctionIndex is not { } index)
        {
            return;
        }

        var name = CanonicalAbiNames.StartupSnapshot(target);
        exports.Add(new(name, index));
        boundaryEntries.Add(_boundaries.Build(new(
            functions, importCount, index, name, ManagedBoundaryKind.InternalRuntimeDispatch, false)));
    }
}
