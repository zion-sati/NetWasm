// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Debugging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class HotReloadBuildWriter : IHotReloadBuildWriter
{
    public byte[] Write(byte[] bytes, HotReloadBuild build)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(build);
        var content = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(content))
        {
            json.WriteStartObject();
            json.WriteString("program", build.Program);
            json.WriteString("build", build.Id);
            if (build.From is { } from) json.WriteString("from", from);
            json.WriteEndObject();
        }
        return WasmCustomSections.Replace(bytes, static name => name == HotReloadExports.BuildSection,
            [new(HotReloadExports.BuildSection, content.WrittenSpan.ToArray())]);
    }
}
