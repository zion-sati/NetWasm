// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>An index a unit's body names by symbol, as its record holds it.</summary>
internal readonly record struct UnitRelocationRecord(int Offset, int Length, WasmIndexSpace Space, bool IsSigned33);
