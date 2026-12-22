// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface ITerminalBranchPathReader
{
    // The paths through the if at a top-level region, or null when both arms always leave the method.
    TerminalBranchPaths? Read(TerminalFrameFacts facts, StructuredIf branch, int at);
}
