// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

/// <summary>What a function added to a module, or a call to one, must know of the module.</summary>
/// <param name="OfFunctions">The type of each function, imported ones first, by index.</param>
/// <param name="ImportedFunctionCount">How many of them are imported.</param>
/// <param name="ParameterCounts">How many parameters each function type has.</param>
/// <param name="TableCount">The module's tables, imported ones included: a new table's index.</param>
public sealed record WasmFunctionTypes(
    IReadOnlyList<uint> OfFunctions, int ImportedFunctionCount, IReadOnlyList<int> ParameterCounts, uint TableCount);
