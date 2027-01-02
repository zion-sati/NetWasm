// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IWorkerClientSourceWriter
{
    /// <summary>Writes the entry the page's module with <c>createWorker()</c> is bundled from. The request is already checked.</summary>
    string Write(WorkerClientEntryRequest request);
}
