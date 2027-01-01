// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// Puts a compile whose program knows its parts by the running program's numbers into that program's module: the functions and
/// data that differ, and those it lacks after its own.
/// </summary>
internal sealed class RunningModulePlacer(
    RunningProgram running,
    IModuleInterfaceComparer interfaces,
    IRunningDataComparer data,
    IRunningModuleWriter modules,
    IKeptLayoutReader layouts,
    IEmittedUnitRelocator units,
    IRunningPatchPlanner patches,
    IBaseModuleChangeCollector baseChanges) : IModulePlacer
{
    private readonly RunningProgram _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IModuleInterfaceComparer _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly IRunningDataComparer _data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly IRunningModuleWriter _modules = modules ?? throw new ArgumentNullException(nameof(modules));
    private readonly IKeptLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IEmittedUnitRelocator _units = units ?? throw new ArgumentNullException(nameof(units));
    private readonly IRunningPatchPlanner _patches = patches ?? throw new ArgumentNullException(nameof(patches));
    private readonly IBaseModuleChangeCollector _baseChanges = baseChanges ?? throw new ArgumentNullException(nameof(baseChanges));

    public PlacedModule Place(WasmModuleEmissionResult emission, ManagedLayoutSnapshot layouts, CompiledUnitState? units, ProgramTypeNames? names)
    {
        ArgumentNullException.ThrowIfNull(emission);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(units);
        var parts = emission.Parts!;
        var functions = Functions(parts, emission.FunctionIndices!.RunningIndices);
        if (_interfaces.Difference(_running.Module, emission.Module, functions) is { } differs) throw Obstacle($"the edit changes the module's {differs}");
        if (emission.RuntimeFeatures.Except(_running.RuntimeFeatures).FirstOrDefault() is { } feature) throw Obstacle($"the edit needs {feature} of the runtime");
        var count = Math.Max(_running.Numbers.NextFunction, functions.Values.Max() + 1);
        if (count > _running.Numbers.EndFunction || parts.NextAddress > _running.Numbers.EndAddress || layouts.RegisteredTypeCount >= _running.Numbers.TypeCapacity)
            throw Obstacle("the room for what edits add is full");
        var changes = _data.Compare(_running, parts, layouts.StaticData.Placements.Concat(parts.Placements));
        var written = _modules.Write(new(_running.Module, emission.Module, functions, changes.Module));
        var own = parts with
        {
            // The filter dispatcher this compile wrote asks only the filters it has, so an edit that needs another adds it again.
            Functions = _running.Numbers.Functions.RemoveRange(_running.Numbers.Filters.Values.Select(AddedFilterFunctionEmitter.FilterSymbol)).SetItems(
                parts.Functions.Select(function => KeyValuePair.Create(function.Key, functions[function.Value]))),
            StartFunctions = [.. parts.StartFunctions.Select(function => functions[function])],
            AddedTypeObjectFunctions = [.. parts.AddedTypeObjectFunctions.Select(function => functions[function])],
            EntryFunctions = [.. parts.EntryFunctions.Select(function => functions[function])],
            RuntimeDispatchers = [.. parts.RuntimeDispatchers.Select(function => functions[function])],
        };
        _units.Relocate(units, functions);
        var placed = emission with { Module = written.Bytes, FunctionCount = count, Parts = own, FunctionIndices = units.Target!.FunctionIndices };
        var patch = _patches.Plan(_running, placed, layouts, _layouts.Read(layouts), units.Target!.RuntimeImportSelection, new(written.Changed, changes.Patch) { OwnData = changes.Own }, names);
        ImmutableArray<int> slotted =
            [.. _running.SlottedFunctions, .. Enumerable.Range(_running.Numbers.NextFunction, count - _running.Numbers.NextFunction)];
        return patch.Holds(out var content, out var obstacle)
            ? new(placed)
            {
                SlottedFunctions = slotted,
                Content = content,
                StaticConstructors = _running.StaticConstructors,
                BaseChanges = _baseChanges.Collect(_running.WholeModule, _running.BaseChanges, content),
                Account = string.Create(CultureInfo.InvariantCulture, $"running program: takes {content.Functions.Length} functions of an ordinary compile\n"),
            }
            : new(placed) { SlottedFunctions = slotted, RestartReason = obstacle, Account = $"running program: starts again ({obstacle})\n" };
    }

    // The emission gave a function it names in a value its index already; the others take theirs by their names.
    private ImmutableDictionary<int, int> Functions(ModuleParts parts, ImmutableDictionary<int, int> given)
    {
        var next = Math.Max(_running.Numbers.NextFunction, given.Values.DefaultIfEmpty(-1).Max() + 1);
        return parts.Functions.OrderBy(static function => function.Value).ToImmutableDictionary(static function => function.Value,
            function => given.TryGetValue(function.Value, out var index) || _running.Numbers.Functions.TryGetValue(function.Key, out index) ? index : next++);
    }

    private static RunningProgramObstacleException Obstacle(string obstacle) => new(obstacle);
}
