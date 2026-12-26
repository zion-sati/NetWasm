// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Gives back the frame whose address the local holds and whose size is the one it was allocated with, and everything
// allocated after it.
internal interface IValueFrameReleaser
{
    void Release(IWasmInstructionWriter code, int frameLocal, int size);
}
