// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class PatchStartWriter : IPatchStartWriter
{
    private const byte NoLocals = 0x00, I32Constant = 0x41, I64Constant = 0x42, CallIndirect = 0x11, Miscellaneous = 0xfc, MemoryFill = 11, Memory = 0,
        End = 0x0b;

    public void Write(ImmutableArray<PatchStartCall> calls, ImmutableArray<DataSegment> read, SlottedCalls slots, bool memory64, WasmMergeSink code)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(code);
        var addressConstant = memory64 ? I64Constant : I32Constant;
        var body = new WasmMergeSink(calls.Length * 24 + read.Length * 12 + 2);
        body.Byte(NoLocals);
        foreach (var call in calls)
        {
            foreach (var argument in call.Arguments)
            {
                body.Byte(argument.IsAddress ? addressConstant : I32Constant);
                body.Signed((uint)argument.Value);
            }
            body.Byte(I32Constant);
            body.Signed((uint)call.Function);
            body.Byte(CallIndirect);
            body.Unsigned(slots.Types[(uint)call.Function]);
            body.Unsigned(slots.Table);
        }
        foreach (var segment in read)
        {
            body.Byte(addressConstant);
            body.Signed((uint)segment.Address);
            body.Byte(I32Constant);
            body.Signed(0);
            body.Byte(addressConstant);
            body.Signed((uint)segment.Data.Length);
            body.Byte(Miscellaneous);
            body.Unsigned(MemoryFill);
            body.Byte(Memory);
        }
        body.Byte(End);
        code.Unsigned((uint)body.Length);
        code.Write(body.Written);
    }
}
