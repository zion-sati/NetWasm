// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class ModulePlacerFactory(
    IModuleInterfaceComparer interfaces,
    IRunningDataComparer data,
    IRunningModuleWriter modules,
    IKeptLayoutReader layouts,
    IEmittedUnitRelocator units,
    IRunningPatchPlanner patches,
    IBaseModuleChangeCollector baseChanges) : IModulePlacerFactory
{
    private readonly IModuleInterfaceComparer _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly IRunningDataComparer _data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly IRunningModuleWriter _modules = modules ?? throw new ArgumentNullException(nameof(modules));
    private readonly IKeptLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IEmittedUnitRelocator _units = units ?? throw new ArgumentNullException(nameof(units));
    private readonly IRunningPatchPlanner _patches = patches ?? throw new ArgumentNullException(nameof(patches));
    private readonly IBaseModuleChangeCollector _baseChanges = baseChanges ?? throw new ArgumentNullException(nameof(baseChanges));

    public IModulePlacer Create(RunningProgram? running) => running is null
        ? new StartingModulePlacer()
        : new RunningModulePlacer(running, _interfaces, _data, _modules, _layouts, _units, _patches, _baseChanges);
}
