// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSharedFunctionPlanner
{
    WasmSharedFunction Plan(WasmSimilarFunctions functions, int parameterCount);
}
