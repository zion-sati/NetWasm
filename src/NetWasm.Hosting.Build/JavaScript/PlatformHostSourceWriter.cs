// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the entry of a generated host to the writer for where it runs.</summary>
internal sealed class PlatformHostSourceWriter : IPageHostSourceWriter
{
    private readonly FrozenDictionary<PageHostPlatform, IPageHostSourceWriter> _writers;

    public PlatformHostSourceWriter(IReadOnlyDictionary<PageHostPlatform, IPageHostSourceWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = writers.ToFrozenDictionary();
    }

    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _writers.TryGetValue(request.Platform, out var writer)
            ? writer.Write(request)
            : throw new ArgumentException($"No generated host runs on {request.Platform}.", nameof(request));
    }
}
