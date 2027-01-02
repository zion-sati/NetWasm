// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IEmittedUnitRelocator
{
    // Gives the compile's function indices, by which later edits of the program find its functions, those the running
    // program's module has.
    void Relocate(CompiledUnitState units, ImmutableDictionary<int, int> functions);
}
