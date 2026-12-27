// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmCoreModuleSimilarFunctionEditor
{
    // Merges the similar functions of the core module at one path into another; returns how many it merged.
    int Merge(string inputPath, string outputPath);
}
