// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// The last compile of a project, as the loaded compiler read it from the disk before the next edit. One request takes it, whether
/// that is served or not, and it is read again from what is on the disk then, so nothing passes from one edit to the next in memory.
/// </summary>
internal sealed record HeldCompile(LastCompilationInputs Inputs, UnitKeptCompile Kept, UnitFunctionIndices Functions)
{
    // Its plans, over the assemblies the last compile read. None where those were replaced before it was read, or its plans
    // cannot be replayed.
    public UnitPlans? Plans { get; init; }
}
