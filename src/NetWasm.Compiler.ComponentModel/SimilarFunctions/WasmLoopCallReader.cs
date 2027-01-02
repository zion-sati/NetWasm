// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmLoopCallReader : IWasmLoopCallReader
{
    public IReadOnlyList<WasmLoopCall> Read(byte[] coreModule, WasmMergeRange body)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var instructions = new List<WasmBodyInstruction>();
        WasmBodyInstructionReader.Read(coreModule, body, instructions);
        var blocks = new WasmOpenBlocks();
        foreach (var (offset, next, opcode) in instructions)
        {
            var at = offset + 1;
            switch (opcode)
            {
                case WasmSharedFunctionCode.Block or WasmSharedFunctionCode.Loop or WasmSharedFunctionCode.If or WasmSharedFunctionCode.TryTable:
                    blocks.Open(opcode, offset);
                    break;
                case WasmSharedFunctionCode.End:
                    blocks.Close(next);
                    break;
                case WasmSharedFunctionCode.Branch or WasmSharedFunctionCode.BranchIf:
                    blocks.Branch(WasmMergeRead.Unsigned(coreModule, ref at));
                    break;
                case WasmSharedFunctionCode.BranchTable:
                    // The count leaves the default target out.
                    for (var left = WasmMergeRead.Unsigned(coreModule, ref at) + 1; left > 0; left--)
                        blocks.Branch(WasmMergeRead.Unsigned(coreModule, ref at));
                    break;
                case WasmSharedFunctionCode.Call:
                    blocks.Call(offset);
                    break;
            }
        }
        return blocks.LoopCalls;
    }
}
