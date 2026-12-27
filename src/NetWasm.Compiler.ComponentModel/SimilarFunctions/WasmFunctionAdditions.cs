// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// A function to add to a module: its type's index and its body.
public sealed record WasmAddedFunction(uint Type, byte[] Body);

/// <summary>What a module gains after its own entries, so that no index of it changes.</summary>
/// <param name="Types">Function types.</param>
/// <param name="Functions">Functions, after the module's last.</param>
/// <param name="Bodies">New bodies of the module's own functions, by defined function; null where one stays.</param>
/// <param name="Table">The functions a new table holds from its first slot, by index; no table without any.</param>
public sealed record WasmFunctionAdditions(
    IReadOnlyList<byte[]> Types, IReadOnlyList<WasmAddedFunction> Functions, IReadOnlyList<byte[]?> Bodies,
    IReadOnlyList<uint> Table);
