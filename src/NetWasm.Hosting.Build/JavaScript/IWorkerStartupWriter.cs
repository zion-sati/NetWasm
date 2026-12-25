// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Writes the JavaScript of the build a page starts its worker with, within an asynchronous function.</summary>
internal interface IWorkerStartupWriter
{
    WorkerStartup Write(WorkerClientEntryRequest request);
}
