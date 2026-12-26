// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The module lists the files itself.</summary>
internal sealed class ListedPageBuildWriter : IPageModuleBuildWriter
{
    private const string Name = "files";

    private readonly IHostFileListWriter _files;

    public ListedPageBuildWriter(IHostFileListWriter files)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public PageModuleBuild Write(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new(_files.Write(Name, request.HostFiles), Name,
            [.. request.HostFiles.Where(file => file.Kind != PageHostFile.LazyPiece).Select(file => file.Name)]);
    }
}
