// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal enum RootFrameEntry
{
    // The publication stores at once: the frame is not lazy, is already entered here, or was just entered.
    Unguarded,

    // The publication stores inside a block that runs only when the method has entered its frame.
    Guarded,

    // Nothing is stored, and the frame is not entered.
    NothingToPublish,
}
