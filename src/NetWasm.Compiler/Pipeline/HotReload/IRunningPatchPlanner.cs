// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningPatchPlanner
{
    // What the running program takes of an edit an ordinary compile wrote into its module, given the functions and data that
    // changed, or why it must start again.
    CutoffFinding<PatchContent> Plan(RunningProgram running, WasmModuleEmissionResult placed, ManagedLayoutSnapshot layouts, UnitKeptLayouts kept,
        RuntimeImportSelection imports, PatchContent changed, ProgramTypeNames? names);
}
