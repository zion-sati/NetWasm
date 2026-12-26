// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class StaticImageReader : IStaticImageReader
{
    private const byte I32Constant = 0x41, I64Constant = 0x42, End = 0x0b;

    public byte[] Read(byte[] application, int size)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        var image = new byte[size];
        foreach (var start in WasmMergeModule.Parse(new WasmMergeInput("application", application)).Data)
        {
            var at = start;
            if (WasmMergeRead.Unsigned(application, ref at) != 0 || WasmMergeRead.Byte(application, ref at) is not (I32Constant or I64Constant))
                throw WasmMergeRead.Invalid("a hot-reload build needs data segments at constant addresses");
            var address = Address(application, ref at);
            if (WasmMergeRead.Byte(application, ref at) != End)
                throw WasmMergeRead.Invalid("a hot-reload build needs data segments at constant addresses");
            var length = (int)WasmMergeRead.Unsigned(application, ref at);
            if (address < 0 || address > size - length)
                throw WasmMergeRead.Invalid("a hot-reload build's data ends after its static data");
            application.AsSpan(at, length).CopyTo(image.AsSpan(address));
        }
        return image;
    }

    // An address below 2 GiB, which a signed LEB128 value of either width writes alike.
    private static int Address(byte[] application, ref int at)
    {
        var value = 0L;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var next = WasmMergeRead.Byte(application, ref at);
            value |= (long)(next & 0x7f) << shift;
            if ((next & 0x80) == 0) return (next & 0x40) == 0 && value <= int.MaxValue ? (int)value : -1;
        }
        return -1;
    }
}
