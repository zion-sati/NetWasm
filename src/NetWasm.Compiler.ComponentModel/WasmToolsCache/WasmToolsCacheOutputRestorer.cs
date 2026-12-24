// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal sealed class WasmToolsCacheOutputRestorer : IWasmToolsCacheOutputRestorer
{
    public bool Restore(string? outputPath, byte[]? output)
    {
        if (outputPath is null)
        {
            return true;
        }
        try
        {
            File.WriteAllBytes(outputPath, output!);
            return true;
        }
        catch (Exception exception) when (WasmToolsCacheFailures.IsFileSystemFailure(exception))
        {
            return false;
        }
    }
}
