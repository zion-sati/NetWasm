// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmCoreModuleTrapBranchSplitEditor
{
    // Splits the joined trap branches of the core module at one path into another; returns how many it split.
    int Split(string inputPath, string outputPath);
}
