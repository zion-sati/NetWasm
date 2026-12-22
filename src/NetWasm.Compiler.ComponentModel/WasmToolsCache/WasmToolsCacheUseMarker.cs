// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// An entry's write time is its last use.
internal sealed class WasmToolsCacheUseMarker : IWasmToolsCacheUseMarker
{
    public void Mark(string path) =>
        WasmToolsCacheFailures.Tolerate(() => File.SetLastWriteTimeUtc(path, DateTime.UtcNow));
}
