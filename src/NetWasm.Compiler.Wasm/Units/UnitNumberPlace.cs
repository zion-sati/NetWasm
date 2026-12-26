// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A constant in a compiled body made of the program's numbers: where its signed LEB128 is, and what it is made of.</summary>
internal readonly record struct UnitNumberPlace(int Offset, int Length, NumberConstant Constant);
