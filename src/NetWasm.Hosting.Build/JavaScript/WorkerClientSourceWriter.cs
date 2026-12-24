// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the entry to the writer of the client of the host its worker runs.</summary>
internal sealed class WorkerClientSourceWriter : IWorkerClientSourceWriter
{
    private readonly IWorkerClientSourceWriter _general;
    private readonly IWorkerClientSourceWriter _generated;

    public WorkerClientSourceWriter(IWorkerClientSourceWriter general, IWorkerClientSourceWriter generated)
    {
        _general = general ?? throw new ArgumentNullException(nameof(general));
        _generated = generated ?? throw new ArgumentNullException(nameof(generated));
    }

    public string Write(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.HostFiles is null ? _general : _generated).Write(request);
    }
}
