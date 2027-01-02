// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class ModuleDataAppender(IAppendedDataWriter data) : IModuleDataAppender
{
    private const byte DataSection = 11;

    private readonly IAppendedDataWriter _data = data ?? throw new ArgumentNullException(nameof(data));

    public byte[] Append(byte[] application, ImmutableArray<DataSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (segments.IsEmpty) return application;
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("application", application));
        var written = _data.Write(parsed, segments);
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
                output.Section(id, Segments(count, application.AsSpan(at, end - at), segments.Length, written));
                appended = true;
            }
            else
            {
                output.Write(application.AsSpan(section, end - section));
            }
            at = end;
        }
        // Data is the last section but custom ones, which stand anywhere.
        if (!appended) output.Section(DataSection, Segments(0, [], segments.Length, written));
        return output.ToArray();
    }

    private static WasmMergeSink Segments(uint count, ReadOnlySpan<byte> own, int added, WasmMergeSink written)
    {
        var section = new WasmMergeSink(own.Length + written.Length + 16);
        section.Unsigned(count + (uint)added);
        section.Write(own);
        section.Write(written.Written);
        return section;
    }
}
