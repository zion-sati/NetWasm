// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Takes memory for a method's frame, or for a stackalloc, from the shadow stack. The memory is aligned to 16 bytes and holds
// whatever was there.
internal interface IValueFrameAllocator
{
    // Puts the frame's address in the local.
    void Allocate(IWasmInstructionWriter code, int size, int frameLocal);

    // Leaves the address on the Wasm stack, for a size known only at run time: an address-sized unsigned value, which the
    // writer may be asked for more than once.
    void Allocate(IWasmInstructionWriter code, Action<IWasmInstructionWriter> size);
}
