// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

// What one instruction of a body names.
internal static class OutlineOperands
{
    // The construct a label names at an instruction, by its depth: -1 for the function's own block. A try_table's catch
    // labels name constructs around the try_table, as a branch's do around the branch.
    public static int Target(WasmBodyInstruction instruction, uint label) => instruction.Depth - 1 - (int)label;

    // The local a local.get, local.set or local.tee names.
    public static int Local(WasmBody body, int instruction)
    {
        var local = body.Instructions[instruction].Index;
        if (local >= body.Locals.Length)
        {
            throw new InvalidOperationException($"Instruction {instruction} names local {local}, past the body's {body.Locals.Length}.");
        }
        return (int)local;
    }

    // The first byte of the type of the construct an instruction opens.
    public static byte BlockType(WasmBody body, int opener) => body.Bytes[body.Instructions[opener].Offset + 1];
}
