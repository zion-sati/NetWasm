// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSimilarFunctionFinder
{
    // The module's similar functions, by their first copy, given the type of each function by index.
    IReadOnlyList<WasmSimilarFunctions> Find(byte[] coreModule, IReadOnlyList<uint> functionTypes);
}
