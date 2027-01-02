// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

// Adds a function body's instructions to a list, in order.
internal static class WasmBodyInstructionReader
{
    public static void Read(byte[] coreModule, WasmMergeRange body, List<WasmBodyInstruction> instructions)
    {
        var last = -1;
        var lastOpcode = (byte)0;
        WasmExpressionRemapper.Walk(coreModule, body.Start, body.Length, (offset, opcode) =>
        {
            if (last >= 0) instructions.Add(new(last, offset, lastOpcode));
            (last, lastOpcode) = (offset, opcode);
        });
        if (last >= 0) instructions.Add(new(last, body.Start + body.Length, lastOpcode));
    }
}
