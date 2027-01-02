// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// A load or store on the way into a loop or in it, by its instruction, and the address it uses: the number of the value
// on the stack, and the whole address as a root value plus a constant, modulo the width of an address.
internal sealed record WasmLoopAccess(WasmBodyInstruction Instruction, WasmMemoryAccess Memory, int Base, int Root, ulong Relative)
{
    // Whether both name one place in one way and hold a whole value of one type there.
    public bool SamePlaceAs(WasmLoopAccess other) =>
        Memory.Whole && other.Memory.Whole && Memory.Type == other.Memory.Type &&
        Base == other.Base && Memory.StaticOffset == other.Memory.StaticOffset;
}
