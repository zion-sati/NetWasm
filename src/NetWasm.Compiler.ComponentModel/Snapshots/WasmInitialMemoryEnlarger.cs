// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Snapshots;

public sealed class WasmInitialMemoryEnlarger : IWasmInitialMemoryEnlarger
{
    private const byte MemorySection = 5;
    private const byte HasMaximum = 1;
    // Setup never needs more than a 32-bit memory holds, on wasm64 either.
    private const ulong AddressablePages = 65536;

    public byte[]? Enlarge(byte[] coreModule, uint pages)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var at = WasmBinaryFormat.Header.Length;
        while (at < coreModule.Length)
        {
            var start = at;
            var id = WasmMergeRead.Byte(coreModule, ref at);
            var size = WasmMergeRead.Unsigned(coreModule, ref at);
            var section = WasmMergeRead.Bytes(coreModule, ref at, size);
            if (id != MemorySection)
            {
                continue;
            }
            if (EnlargeIn(section, pages) is not { } enlarged)
            {
                return null;
            }
            var output = new WasmMergeSink(coreModule.Length + enlarged.Length);
            output.Write(coreModule.AsSpan(0, start));
            output.Section(MemorySection, enlarged);
            output.Write(coreModule.AsSpan(at));
            return output.ToArray();
        }
        throw WasmMergeRead.Invalid("a core module with a startup snapshot defines no memory");
    }

    private static WasmMergeSink? EnlargeIn(ReadOnlySpan<byte> memories, uint pages)
    {
        var at = 0;
        if (WasmMergeRead.Unsigned(memories, ref at) != 1)
        {
            throw WasmMergeRead.Invalid("a core module with a startup snapshot defines more than one memory");
        }
        var flags = WasmMergeRead.Byte(memories, ref at);
        var minimum = (ulong)WasmMergeRead.Unsigned(memories, ref at) + pages;
        var rest = memories[at..];
        var maximum = (flags & HasMaximum) == 0
            ? AddressablePages
            : Math.Min(AddressablePages, WasmMergeRead.Unsigned(memories, ref at));
        if (minimum > maximum)
        {
            return null;
        }
        var section = new WasmMergeSink(16);
        section.Unsigned(1);
        section.Byte(flags);
        section.Unsigned((uint)minimum);
        section.Write(rest);
        return section;
    }
}
