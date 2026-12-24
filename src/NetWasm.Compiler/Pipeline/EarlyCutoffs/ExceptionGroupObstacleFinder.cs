// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class ExceptionGroupObstacleFinder(
    IUnitExceptionGroupDescriber exceptionGroups) : IExceptionGroupObstacleFinder
{
    private readonly IUnitExceptionGroupDescriber _exceptionGroups =
        exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));

    public string? Find(EditedMethods analyzed, WasmMethodLoweringResult lowering, UnitStore store)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(store);
        foreach (var method in analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            var groups = _exceptionGroups.Describe(lowering.Methods[method.Method.Definition.Key],
                method.Body.Body.ExceptionRegions);
            if (groups is null) return $"{name} has an exception filter";
            if (store.Find(name) is not { } unit) return $"{name} has no unit to compare its exception groups with";
            var record = store.Segments[unit.Segment]!.Record(unit.Offset);
            if (!record.HasExceptionGroups || !UnitExceptionGroups.Same(record.ExceptionGroups(), groups.Value))
                return $"{name} changed its exception groups";
        }
        return null;
    }
}
