// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal sealed class WasmToolsCacheEntryReader : IWasmToolsCacheEntryReader
{
    public WasmToolsCacheEntry? Read(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            using var reader = new BinaryReader(File.OpenRead(path), Encoding.UTF8);
            if (reader.ReadUInt32() != WasmToolsCacheEntryFormat.Magic)
            {
                return null;
            }
            var result = new ToolResult(reader.ReadInt32(), reader.ReadString(), reader.ReadString());
            byte[]? output = null;
            if (reader.ReadBoolean())
            {
                var length = reader.ReadInt32();
                output = reader.ReadBytes(length);
                if (output.Length != length)
                {
                    return null;
                }
            }
            return reader.BaseStream.Position == reader.BaseStream.Length
                ? new WasmToolsCacheEntry(result, output)
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or EndOfStreamException)
        {
            return null;
        }
    }
}
