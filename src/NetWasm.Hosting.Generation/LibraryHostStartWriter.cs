// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Names the export that initializes a program whose exports JavaScript then calls, and gives one that schedules work its
/// event loop.
/// </summary>
public sealed class LibraryHostStartWriter : IHostStartWriter
{
    private static readonly HostHelper Events = new("host-program-events.mjs", "createProgramEvents");

    public string Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var initialize = $"initializeExport: \"cm{request.Interop.TargetLayout.ManagedReferenceSize * 8}p2_initialize\"";
        return request.Interop.WithoutEventLoop ? initialize : $"{initialize},\n  createEvents: {Events.Name}";
    }

    public ImmutableArray<HostHelper> FindHelpers(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Interop.WithoutEventLoop ? [] : [Events];
    }
}
