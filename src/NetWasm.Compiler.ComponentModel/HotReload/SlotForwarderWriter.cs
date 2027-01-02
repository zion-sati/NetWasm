// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

// What a host enters a slotted function through: it passes its parameters to the function the slot holds now.
internal sealed class SlotForwarderWriter : ISlotForwarderWriter
{
    private const byte CallIndirect = 0x11, LocalGet = 0x20, I32Constant = 0x41, End = 0x0b;

    public void Write(WasmMergeModule module, uint function, SlottedCalls calls, WasmMergeSink code)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(code);
        var type = calls.Types[function];
        // A function type is its form's byte, then its parameters.
        var at = module.Types[(int)type].Start + 1;
        var parameters = WasmMergeRead.Unsigned(module.Bytes, ref at);
        var body = new WasmMergeSink();
        body.Unsigned(0);
        for (var parameter = 0u; parameter < parameters; parameter++)
        {
            body.Byte(LocalGet);
            body.Unsigned(parameter);
        }
        body.Byte(I32Constant);
        body.Signed(function);
        body.Byte(CallIndirect);
        body.Unsigned(type);
        body.Unsigned(calls.Table);
        body.Byte(End);
        code.Unsigned((uint)body.Length);
        code.Write(body.Written);
    }
}
