// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningNamePlanner
{
    // What a patch tells the running program to name its lines and types as one started now does; nothing where it does already.
    CutoffFinding<PatchSymbolNames> Plan(RunningProgram running, WasmModuleEmissionResult placed, RuntimeImportSelection imports, ProgramTypeNames? types);
}
