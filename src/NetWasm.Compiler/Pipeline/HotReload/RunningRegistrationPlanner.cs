// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A page may have opened on the last build, or on one before it and taken the edits since. So a patch registers all the program
// has, not only what the last build lacks: an edit may bring back what one before it took away.
internal sealed class RunningRegistrationPlanner(ITypeRegistrationPlanner types, IRuntimeImportResolver runtimeImports) : IRunningRegistrationPlanner
{
    private readonly ITypeRegistrationPlanner _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public CutoffFinding<PatchStartCalls> Plan(RunningProgram running, ManagedLayoutSnapshot layouts, RuntimeImportSelection imports)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(layouts);
        var data = layouts.StaticData;
        // A program registers it as it starts, and its collector then reads it in place.
        if (data.Placements.Where(static piece => piece.Key.Kind == StaticDataKind.StaticRootTable)
            .Any(piece => !running.Numbers.StaticData.TryGetValue(piece.Key, out var held) || held.Address != piece.Value.Address))
        {
            return CutoffFinding<PatchStartCalls>.Blocked("the edit adds more static fields that hold references than there is room for");
        }
        var calls = _types.Plan(data.TypeTableAddress, data.TypeObjectRuns, imports);
        return new PatchStartCalls(data.SharedArrayTargetsAddress == 0 ? calls : calls.Add(new(_runtimeImports.Resolve(RuntimeImportSymbol.RegisterSharedArrays, imports),
            [new(data.SharedArrayTargetsAddress, IsAddress: true), new(data.SharedArrayTargetCount)])));
    }
}
