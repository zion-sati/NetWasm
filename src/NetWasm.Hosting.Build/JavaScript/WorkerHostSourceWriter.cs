// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the entry of a worker host to the writer for an ordinary build or for one whose program takes edits.</summary>
internal sealed class WorkerHostSourceWriter(IWorkerHostSourceWriter ordinary, IWorkerHostSourceWriter hotReload)
    : IWorkerHostSourceWriter
{
    private readonly IWorkerHostSourceWriter _ordinary = ordinary ?? throw new ArgumentNullException(nameof(ordinary));
    private readonly IWorkerHostSourceWriter _hotReload = hotReload ?? throw new ArgumentNullException(nameof(hotReload));

    public string Write(WorkerHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.HotReload ? _hotReload : _ordinary).Write(request);
    }
}
