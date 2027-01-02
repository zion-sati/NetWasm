// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IWorkerFactoryWriter
{
    /// <summary>
    /// Writes a worker client's createWorker(). <paramref name="factory"/> is the JavaScript that makes it from <c>files</c>.
    /// </summary>
    string Write(WorkerClientEntryRequest request, string factory);
}
