// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;

namespace NetWasm.Compiler.ComponentModel.Browser.Plans;

// A browser link plan has no operation that keeps a loop's stored values in locals (WasmHeldValues), which the browser's
// core-link executor would have to run, so in a browser link's loops each load reads memory.
internal sealed class BrowserLinkHeldValueSkip : IWasmCoreModuleHeldValueEditor
{
    public int Hold(string inputPath, string outputPath, bool keepsTraps) => 0;
}
