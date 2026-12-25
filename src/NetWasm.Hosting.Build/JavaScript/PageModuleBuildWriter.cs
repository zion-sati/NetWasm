// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>Leaves the build's description to the writer for the host the module opens.</summary>
internal sealed class PageModuleBuildWriter : IPageModuleBuildWriter
{
    private readonly IPageModuleBuildWriter _manifest;
    private readonly IPageModuleBuildWriter _listed;
    private readonly IPageModuleBuildWriter _latest;
    private readonly IPageModuleBuildWriter _latestFiles;

    public PageModuleBuildWriter(
        IPageModuleBuildWriter manifest, IPageModuleBuildWriter listed, IPageModuleBuildWriter latest, IPageModuleBuildWriter latestFiles)
    {
        _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        _listed = listed ?? throw new ArgumentNullException(nameof(listed));
        _latest = latest ?? throw new ArgumentNullException(nameof(latest));
        _latestFiles = latestFiles ?? throw new ArgumentNullException(nameof(latestFiles));
    }

    public PageModuleBuild Write(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        // A generated host is given its files, and the general one finds them in the deployment manifest.
        var (given, latest) = request.HostFiles is not null ? (_listed, _latestFiles) : (_manifest, _latest);
        return (request.OpensLatestBuild ? latest : given).Write(request);
    }
}
