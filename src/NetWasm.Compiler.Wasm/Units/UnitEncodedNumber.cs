// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>One of the program's numbers in an encoded answer: the 32 bits from Position on are its value.</summary>
internal readonly record struct UnitEncodedNumber(int Position, ProgramNumber Number);
