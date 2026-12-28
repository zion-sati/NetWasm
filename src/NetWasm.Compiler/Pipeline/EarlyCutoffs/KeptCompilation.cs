// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The last compile, its facts, its plans, its units and its functions, read for a compile with the same options.</summary>
internal sealed record KeptCompilation(UnitKeptCompile Compile, KeptCompilationFacts Facts, UnitPlans Plans, KeptUnits Units,
    UnitFunctionIndices Functions)
{
    // The first function index the last compile's module does not have; an edit that adds functions gives them the next.
    public int AppendedFrom { get; init; } = int.MaxValue;

    // What the running program learns of the types the edit adds; null when it adds none.
    public AppendedTypeData? AppendedTypes { get; init; }
}
