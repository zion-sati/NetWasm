// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Snapshots;

public sealed class WasmFunctionExportFinder : IWasmFunctionExportFinder
{
    private const byte FunctionKind = 0;

    public bool Finds(byte[] coreModule, string name)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var at = WasmBinaryFormat.Header.Length;
        while (at < coreModule.Length)
        {
            var id = WasmMergeRead.Byte(coreModule, ref at);
            var size = WasmMergeRead.Unsigned(coreModule, ref at);
            var section = WasmMergeRead.Bytes(coreModule, ref at, size);
            if (id == WasmBinaryFormat.ExportSection)
            {
                return FindsIn(section, name);
            }
        }
        return false;
    }

    private static bool FindsIn(ReadOnlySpan<byte> exports, string name)
    {
        var at = 0;
        for (var left = WasmMergeRead.Unsigned(exports, ref at); left > 0; left--)
        {
            var exported = WasmMergeRead.Name(exports, ref at);
            var kind = WasmMergeRead.Byte(exports, ref at);
            WasmMergeRead.Skip(exports, ref at);
            if (kind == FunctionKind && string.Equals(exported, name, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }
}
