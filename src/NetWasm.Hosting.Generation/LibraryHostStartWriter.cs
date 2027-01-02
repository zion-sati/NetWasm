// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Names the export that initializes a program whose exports JavaScript then calls. A program that schedules work also gets its
/// event loop, and one whose collector collects gets the collections its host asks for.
/// </summary>
public sealed class LibraryHostStartWriter : IHostStartWriter
{
    private static readonly HostHelper Collection = new("host-collection.mjs", "createHostCollection");
    private static readonly HostHelper Events = new("host-program-events.mjs", "createProgramEvents");

    public string Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var start = $"initializeExport: \"cm{request.Interop.TargetLayout.ManagedReferenceSize * 8}p2_initialize\"";
        if (!request.Interop.WithoutEventLoop) start += $",\n  createEvents: {Events.Name}";
        if (!request.NeverCollects) start += $",\n  createCollection: {Collection.Name}";
        return start;
    }

    public ImmutableArray<HostHelper> FindHelpers(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var helpers = ImmutableArray.CreateBuilder<HostHelper>();
        if (!request.Interop.WithoutEventLoop) helpers.Add(Events);
        if (!request.NeverCollects) helpers.Add(Collection);
        return helpers.ToImmutable();
    }
}
