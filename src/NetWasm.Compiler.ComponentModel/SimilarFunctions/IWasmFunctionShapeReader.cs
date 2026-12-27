// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmFunctionShapeReader
{
    // The shape of a body, given the type of each function of the module by index.
    WasmFunctionShape Read(byte[] coreModule, WasmMergeRange body, IReadOnlyList<uint> functionTypes);
}
