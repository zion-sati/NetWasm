// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Finds, in one function body, the two shapes <see cref="WasmLoopBranchLayout"/> lays out: each br_if whose target
/// lies outside a loop that encloses it, and each loop whose body ends in a two-armed if followed by a short
/// straight-line test and br_if 0. It reads the body once, keeping only the enclosing blocks.
/// </summary>
public interface IWasmLoopBodyPlanner
{
    WasmLoopBodyPlan Plan(
        byte[] coreModule,
        IReadOnlyList<WasmBodyInstruction> instructions,
        WasmFunctionSignature signature,
        IReadOnlyList<WasmFunctionSignature> types);
}
