// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// One of several similar functions: its index among the defined functions, its body and the values at its places.
public sealed record WasmFunctionCopy(int Function, WasmMergeRange Body, IReadOnlyList<WasmFunctionPlace> Places);

// Two or more functions of one type that differ only in the values at their places, in module order.
public sealed record WasmSimilarFunctions(uint Type, IReadOnlyList<WasmFunctionCopy> Copies);
