// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSharedFunctionProfitability
{
    // Whether the shared function is worth having in a module of that many functions.
    bool Pays(WasmSharedFunction merged, uint functionCount);
}
