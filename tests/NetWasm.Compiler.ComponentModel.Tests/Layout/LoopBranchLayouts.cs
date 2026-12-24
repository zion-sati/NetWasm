// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

// The loop branch layout composed of its real actors, as the compiler composes it.
internal static class LoopBranchLayouts
{
    public static WasmLoopBranchLayout Create() => new(
        new WasmOffsetSectionGuard(), new WasmFunctionSignatureReader(), new WasmLoopBodyLayout(new WasmLoopBodyPlanner(), new WasmLoopBodyWriter()), new WasmCodeSectionRebuilder());
}
