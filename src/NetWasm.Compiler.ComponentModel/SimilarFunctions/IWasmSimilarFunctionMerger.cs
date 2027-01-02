// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSimilarFunctionMerger
{
    // The module with each set of similar functions worth it merged; the module itself when there is none.
    WasmSimilarFunctionMergeResult Merge(byte[] coreModule);
}

// Functions counts the functions that now call a shared body.
public sealed record WasmSimilarFunctionMergeResult(byte[] Module, int Functions);
