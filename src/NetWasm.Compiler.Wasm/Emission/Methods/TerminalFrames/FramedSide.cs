// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

// Which arm enters the frames, and whether the root frame goes with it.
internal sealed record FramedSide(bool First, bool DefersRootFrame);
