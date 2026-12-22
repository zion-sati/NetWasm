// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Where a unit is: a manifest segment ordinal and a record offset in it.</summary>
internal readonly record struct UnitLocation(int Segment, int Offset);
