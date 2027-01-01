// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeMaterializationCacheUseMarker : IRuntimeMaterializationCacheUseMarker
{
    public void Mark(string entryDirectory)
    {
        try
        {
            Directory.SetLastWriteTimeUtc(entryDirectory, DateTime.UtcNow);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another build may have removed the entry since; its bytes are read already.
        }
    }
}
