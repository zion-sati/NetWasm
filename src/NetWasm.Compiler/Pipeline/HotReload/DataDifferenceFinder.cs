// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class DataDifferenceFinder : IDataDifferenceFinder
{
    // Equal bytes shorter than a segment's own header do not end one.
    private const int ShortestGap = 8;

    public IEnumerable<DataSegment> Find(DataSegment segment, byte[] image)
    {
        var bytes = segment.Data;
        for (var at = 0; at < bytes.Length; at++)
        {
            if (bytes[at] == image[segment.Address + at]) continue;
            var last = at;
            for (var next = at + 1; next < bytes.Length && next - last <= ShortestGap; next++)
            {
                if (bytes[next] != image[segment.Address + next]) last = next;
            }
            yield return new(segment.Address + at, bytes[at..(last + 1)]);
            at = last;
        }
    }
}
