// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;

namespace NetWasm.Compiler.ComponentModel.Browser.Plans;

// A browser link plan has no operation that splits joined trap branches (WasmTrapBranchSplitter), which the browser's
// core-link executor would have to run, so a browser link keeps the branches of its last wasm-opt pass.
internal sealed class BrowserLinkTrapBranchSplitSkip : IWasmCoreModuleTrapBranchSplitEditor
{
    public int Split(string inputPath, string outputPath) => 0;
}
