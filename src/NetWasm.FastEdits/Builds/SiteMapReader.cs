// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits.Builds;

internal sealed class SiteMapReader : ISiteMapReader
{
    public IEnumerable<string> Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return JsonSerializer.Deserialize(File.ReadAllBytes(path), SessionNoteJsonContext.Default.SiteMap)?.Files?.Keys ?? [];
    }
}
