// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

// The body laid out, or null when its plan changes nothing, and what the layout changed.
public sealed record WasmLoopBodyLayoutResult(byte[]? Body, WasmLoopBranchLayoutCounts Counts);

public interface IWasmLoopBodyLayout
{
    // One function body's loops laid out so that an iteration's forward branches fall through (see WasmLoopBranchLayout).
    WasmLoopBodyLayoutResult Lay(
        byte[] coreModule,
        WasmMergeRange body,
        WasmFunctionSignature signature,
        IReadOnlyList<WasmFunctionSignature> types);
}
