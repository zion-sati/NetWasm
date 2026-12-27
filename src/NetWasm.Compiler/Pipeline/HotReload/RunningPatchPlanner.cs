// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class RunningPatchPlanner(
    IRunningLayoutComparer layouts,
    IRunningRegistrationPlanner registrations,
    IRunningNamePlanner names) : IRunningPatchPlanner
{
    private readonly IRunningLayoutComparer _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRunningRegistrationPlanner _registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));
    private readonly IRunningNamePlanner _names = names ?? throw new ArgumentNullException(nameof(names));

    public CutoffFinding<PatchContent> Plan(RunningProgram running, WasmModuleEmissionResult placed, ManagedLayoutSnapshot layouts, UnitKeptLayouts kept,
        RuntimeImportSelection imports, PatchContent changed, ProgramTypeNames? names)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(placed);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(changed);
        var (numbers, parts) = (running.Numbers, placed.Parts!);
        if (_layouts.Difference(running.Layouts, kept) is { } moved) return Blocked($"the edit lays {moved} out differently");
        var slotted = running.SlottedFunctions.ToHashSet();
        var functions = changed.Functions.Except(parts.StartFunctions).ToImmutableArray();
        var direct = functions.Where(function => function < numbers.NextFunction && !slotted.Contains(function)).ToHashSet();
        if (functions.Any(parts.EntryFunctions.Contains))
            return Blocked("the edit changes how the program starts: the form of its Main, or its module initializers");
        if (direct.Count != 0)
        {
            return Blocked($"the edit changes {direct.Count} functions of its libraries, " +
                $"{parts.Functions.Where(function => direct.Contains(function.Value)).Select(static function => function.Key).Order(StringComparer.Ordinal).First()} first");
        }
        if (!_registrations.Plan(running, layouts, imports).Holds(out var calls, out var unregistered)) return Blocked(unregistered);
        var content = changed with
        {
            Functions = functions,
            From = HotReloadBuild.Identify(running.Module),
            Registrations = calls.Calls,
            // WasmModuleEmitter gives every module one, whatever the program needs of the runtime.
            StateInitializer = parts.StartFunctions.Single(),
        };
        if (!_names.Plan(running, placed, imports, names).Holds(out var told, out var unnamed)) return Blocked(unnamed);
        return told.Calls.IsEmpty ? content : content with { Names = told };
    }

    private static CutoffFinding<PatchContent> Blocked(string obstacle) => CutoffFinding<PatchContent>.Blocked(obstacle);
}
