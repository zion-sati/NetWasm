// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// A function's body with the values at its places taken out. Two functions of one type with equal skeletons do the same
// but for those values: a call keeps its callee's type in the skeleton, and a constant its own.
public sealed record WasmFunctionShape(byte[] Skeleton, IReadOnlyList<WasmFunctionPlace> Places);
