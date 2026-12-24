// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface ITerminalBranchPlacer
{
    // The plan that moves the frames into an arm of the if at a top-level region, or null.
    TerminalBranchValueFramePlan? Place(TerminalFrameFacts facts, int at);
}
