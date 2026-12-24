// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

// A direct call of a slotted function becomes an indirect one of its slot, whose number is the function's index. The
// function's reference would pin the function the module began with, so a body that takes one fails.
internal sealed class SlottedCallRewriter : ISlottedCallRewriter
{
    private const byte Call = 0x10, CallIndirect = 0x11, ReturnCall = 0x12, ReturnCallIndirect = 0x13, I32Constant = 0x41,
        ReferenceFunction = 0xd2;

    public void Rewrite(byte[] module, WasmMergeRange body, SlottedCalls calls, WasmMergeSink code)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(code);
        var sites = Sites(module, body, calls);
        if (sites.Count == 0)
        {
            code.Unsigned((uint)body.Length);
            code.Write(module.AsSpan(body.Start, body.Length));
            return;
        }
        var rewritten = new WasmMergeSink(body.Length + sites.Count * 8);
        var copied = body.Start;
        foreach (var (start, end, function) in sites)
        {
            rewritten.Write(module.AsSpan(copied, start - copied));
            rewritten.Byte(I32Constant);
            rewritten.Signed(function);
            rewritten.Byte(module[start] == Call ? CallIndirect : ReturnCallIndirect);
            rewritten.Unsigned(calls.Types[function]);
            rewritten.Unsigned(calls.Table);
            copied = end;
        }
        rewritten.Write(module.AsSpan(copied, body.Start + body.Length - copied));
        code.Unsigned((uint)rewritten.Length);
        code.Write(rewritten.Written);
    }

    private static List<(int Start, int End, uint Function)> Sites(byte[] module, WasmMergeRange body, SlottedCalls calls)
    {
        var sites = new List<(int, int, uint)>();
        WasmExpressionRemapper.Walk(module, body.Start, body.Length, (offset, opcode) =>
        {
            if (opcode is not (Call or ReturnCall or ReferenceFunction)) return;
            var at = offset + 1;
            var function = WasmMergeRead.Unsigned(module, ref at);
            if (!calls.Types.ContainsKey(function)) return;
            if (opcode == ReferenceFunction)
                throw WasmMergeRead.Invalid($"a hot-reload build cannot replace function {function}, whose reference the module takes");
            sites.Add((offset, at, function));
        });
        return sites;
    }
}
