// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmLoopCallReader
{
    // The direct calls of a function's body that run on every turn of the innermost loop around them, in order.
    IReadOnlyList<WasmLoopCall> Read(byte[] coreModule, WasmMergeRange body);
}
