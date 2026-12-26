// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the build's description to the writer for the build the module opens.</summary>
internal sealed class PageModuleBuildWriter : IPageModuleBuildWriter
{
    private readonly IPageModuleBuildWriter _listed;
    private readonly IPageModuleBuildWriter _latest;

    public PageModuleBuildWriter(IPageModuleBuildWriter listed, IPageModuleBuildWriter latest)
    {
        _listed = listed ?? throw new ArgumentNullException(nameof(listed));
        _latest = latest ?? throw new ArgumentNullException(nameof(latest));
    }

    public PageModuleBuild Write(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.OpensLatestBuild ? _latest : _listed).Write(request);
    }
}
