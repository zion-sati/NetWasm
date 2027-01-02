// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IWorkerHostSourceWriter
{
    /// <summary>Writes the entry a worker's script is bundled from. The request is already checked.</summary>
    string Write(WorkerHostEntryRequest request);
}
