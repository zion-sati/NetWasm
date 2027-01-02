// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSharedCopySelector
{
    // Those of the similar functions that one body can serve without making a short loop of theirs slower; lengths has the bytes of each function of the module.
    WasmSimilarFunctions Choose(byte[] coreModule, WasmSimilarFunctions functions, IReadOnlyList<int?> lengths);
}
