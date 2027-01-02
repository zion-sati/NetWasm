// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

/// <summary>Where the functions that shared bodies call through a table stand.</summary>
/// <param name="Index">The table's index.</param>
/// <param name="FirstSlot">The slot of the first of them.</param>
/// <param name="IsModules">Whether the module has the table already, which then grows by them; a new one otherwise.</param>
public sealed record WasmSharedFunctionTable(uint Index, uint FirstSlot, bool IsModules);

/// <summary>Functions, by index, that a table gets from its first free slot on.</summary>
public sealed record WasmAddedSlots(WasmSharedFunctionTable Table, IReadOnlyList<uint> Functions);
