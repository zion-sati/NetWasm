// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The client lists the files of its build itself.</summary>
internal sealed class ListedWorkerFactoryWriter : IWorkerFactoryWriter
{
    private readonly IHostFileListWriter _files;

    public ListedWorkerFactoryWriter(IHostFileListWriter files)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public string Write(WorkerClientEntryRequest request, string factory)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(factory);
        return $"{_files.Write("files", request.HostFiles)}export const createWorker = {factory};{System.Environment.NewLine}";
    }
}
