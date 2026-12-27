// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// A place in a function's body where a similar function may differ: a numeric constant or a direct call. Value is the
// constant's bits or the called function's index; the instruction runs from Offset to Next.
public readonly record struct WasmFunctionPlace(int Offset, int Next, byte Opcode, long Value)
{
    public bool IsCall => Opcode == WasmSharedFunctionCode.Call;
}
