// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the build's description to the writer for the host the module opens.</summary>
internal sealed class PageModuleBuildWriter : IPageModuleBuildWriter
{
    private readonly IPageModuleBuildWriter _manifest;
    private readonly IPageModuleBuildWriter _listed;

    public PageModuleBuildWriter(IPageModuleBuildWriter manifest, IPageModuleBuildWriter listed)
    {
        _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        _listed = listed ?? throw new ArgumentNullException(nameof(listed));
    }

    public PageModuleBuild Write(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.HostFiles is null ? _manifest : _listed).Write(request);
    }
}
