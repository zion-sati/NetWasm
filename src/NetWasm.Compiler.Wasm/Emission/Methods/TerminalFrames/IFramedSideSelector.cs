// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface IFramedSideSelector
{
    // The arm the frames can move into, or null when they cannot move.
    FramedSide? Select(TerminalFrameFacts facts, TerminalBranchPaths paths);
}
