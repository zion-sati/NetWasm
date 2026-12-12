// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmCoreModuleLoopBranchLayoutEditor
{
    // Lays out the loops of the core module at inputPath (IWasmLoopBranchLayout) and writes it to outputPath.
    WasmLoopBranchLayoutCounts LayOut(string inputPath, string outputPath);
}
