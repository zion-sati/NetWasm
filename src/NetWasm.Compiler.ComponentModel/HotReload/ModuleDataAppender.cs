// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class ModuleDataAppender(IStaticDataWriter data) : IModuleDataAppender
{
    private const byte DataSection = 11;

    private readonly IStaticDataWriter _data = data ?? throw new ArgumentNullException(nameof(data));

    public byte[] Append(byte[] application, ImmutableArray<DataSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (segments.IsEmpty) return application;
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("application", application));
        if (parsed.HasDataCount)
            throw WasmMergeRead.Invalid("a hot-reload build needs a module that counts no data segments");
        var memory64 = SingleMemory.Of(parsed).Is64;
        var output = new WasmMergeSink(application.Length + 1024);
        output.Write(WasmBinaryFormat.Header);
        var appended = false;
        var at = WasmBinaryFormat.Header.Length;
        while (at < application.Length)
        {
            var section = at;
            var id = WasmMergeRead.Byte(application, ref at);
            var size = (int)WasmMergeRead.Unsigned(application, ref at);
            var end = at + size;
            if (id == DataSection)
            {
                var count = WasmMergeRead.Unsigned(application, ref at);
                output.Section(id, Segments(count, application.AsSpan(at, end - at), segments, memory64));
                appended = true;
            }
            else
            {
                output.Write(application.AsSpan(section, end - section));
            }
            at = end;
        }
        // Data is the last section but custom ones, which stand anywhere.
        if (!appended) output.Section(DataSection, Segments(0, [], segments, memory64));
        return output.ToArray();
    }

    private WasmMergeSink Segments(uint count, ReadOnlySpan<byte> own, ImmutableArray<DataSegment> segments, bool memory64)
    {
        var section = new WasmMergeSink(own.Length + 256);
        section.Unsigned(count + (uint)segments.Length);
        section.Write(own);
        foreach (var segment in segments) _data.Write(segment, memory64, section);
        return section;
    }
}
