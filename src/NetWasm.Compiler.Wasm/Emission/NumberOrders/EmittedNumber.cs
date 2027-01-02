// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

/// <summary>A constant of a function's body made of the program's numbers, by its place among the body's integer constants.</summary>
internal readonly record struct EmittedNumber(int Ordinal, NumberConstant Constant);
