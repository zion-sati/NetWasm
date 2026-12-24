// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmLoopBodyWriter : IWasmLoopBodyWriter
{
    public byte[] Write(
        byte[] coreModule,
        WasmMergeRange body,
        IReadOnlyList<WasmBodyInstruction> instructions,
        WasmFunctionSignature signature,
        WasmLoopBodyPlan plan)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(plan);
        var at = body.Start;
        var groups = WasmMergeRead.Unsigned(coreModule, ref at);
        var declared = 0u;
        for (var group = 0u; group < groups; group++)
        {
            declared = checked(declared + WasmMergeRead.Unsigned(coreModule, ref at));
            WasmMergeRead.ValueType(coreModule, ref at);
        }
        var writer = new WasmRewrittenLoopBody(coreModule, body.Length + body.Length / 4 + 16,
            checked((uint)signature.Parameters.Length + declared));
        writer.Instructions(instructions, plan);
        var rewritten = new WasmMergeSink(writer.Length + 32);
        writer.Locals(rewritten, body.Start, at, groups);
        rewritten.Write(writer.Written);
        return rewritten.ToArray();
    }
}
