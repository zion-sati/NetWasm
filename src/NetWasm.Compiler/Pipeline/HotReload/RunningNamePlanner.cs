// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class RunningNamePlanner(IPatchSymbolNamePlanner lines, IPatchTypeNamePlanner types) : IRunningNamePlanner
{
    private static readonly PatchSymbolNames Nothing = new([], []);

    private readonly IPatchSymbolNamePlanner _lines = lines ?? throw new ArgumentNullException(nameof(lines));
    private readonly IPatchTypeNamePlanner _types = types ?? throw new ArgumentNullException(nameof(types));

    public CutoffFinding<PatchSymbolNames> Plan(RunningProgram running, WasmModuleEmissionResult placed, RuntimeImportSelection imports, ProgramTypeNames? types)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(placed);
        var next = placed.Parts!.NextAddress;
        if (Lines(running, placed, imports, next) is not { } lines) return Blocked("the names of the lines the edit moved do not fit the room for edits");
        next = lines.Texts.Select(static text => text.Address + text.Data.Length).DefaultIfEmpty(next).Max();
        return Types(running, placed, types, next) is { } added
            ? new PatchSymbolNames([.. lines.Calls, .. added.Calls], [.. lines.Texts, .. added.Texts])
            : Blocked("the names of the types the edit adds do not fit the room for edits");
    }

    private PatchSymbolNames? Lines(RunningProgram running, WasmModuleEmissionResult placed, RuntimeImportSelection imports, int next)
    {
        if (running.Numbers.StackTraces is not { } known) return Nothing;
        var renamed = placed.StackTraceSymbols.Where(symbol => known.Names.GetValueOrDefault(symbol.Id) != symbol.Name).ToImmutableArray();
        return renamed.IsEmpty ? Nothing : _lines.Plan(renamed, next, placed.StaticDataEnd, imports);
    }

    private PatchSymbolNames? Types(RunningProgram running, WasmModuleEmissionResult placed, ProgramTypeNames? names, int next)
    {
        if (names is null) return Nothing;
        var added = names.Types.Where(type => !running.NamedTypes.Contains(type.TypeId)).ToImmutableArray();
        return added.IsEmpty ? Nothing : _types.Plan(added, placed.FunctionIndices!.DirectMethods[names.Receiver].Value, next, placed.StaticDataEnd);
    }

    private static CutoffFinding<PatchSymbolNames> Blocked(string obstacle) => CutoffFinding<PatchSymbolNames>.Blocked(obstacle);
}
