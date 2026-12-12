// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;

namespace NetWasm.Compiler.ComponentModel.Browser.Plans;

// A browser link plan has no operation that orders commutative operands (WasmCommutativeOperandOrder), which the
// browser's core-link executor would have to run, so a browser link keeps the order of its last wasm-opt pass.
internal sealed class BrowserLinkCommutativeOperandOrderSkip : IWasmCoreModuleCommutativeOperandOrderEditor
{
    public int Order(string inputPath, string outputPath) => 0;
}
