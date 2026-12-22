// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmCodeSectionRebuilder : IWasmCodeSectionRebuilder
{
    private const byte CodeSection = 10;

    public byte[] Rebuild(byte[] coreModule, IReadOnlyList<WasmMergeRange> original, IReadOnlyList<byte[]?> bodies)
    {
        var code = new WasmMergeSink(coreModule.Length);
        code.Unsigned((uint)bodies.Count);
        for (var index = 0; index < bodies.Count; index++)
        {
            ReadOnlySpan<byte> body = bodies[index] is { } laidOut
                ? laidOut
                : coreModule.AsSpan(original[index].Start, original[index].Length);
            code.Unsigned((uint)body.Length);
            code.Write(body);
        }
        var output = new WasmMergeSink(coreModule.Length + code.Length);
        output.Write(coreModule.AsSpan(0, WasmBinaryFormat.Header.Length));
        var at = WasmBinaryFormat.Header.Length;
        while (at < coreModule.Length)
        {
            var start = at;
            var id = WasmMergeRead.Byte(coreModule, ref at);
            var size = WasmMergeRead.Unsigned(coreModule, ref at);
            WasmMergeRead.Bytes(coreModule, ref at, size);
            if (id == CodeSection) output.Section(CodeSection, code);
            else output.Write(coreModule.AsSpan(start, at - start));
        }
        return output.ToArray();
    }
}
