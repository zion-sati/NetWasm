// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.JavaScript;

// An edit replaces the files of a site under a page that stays: the page finds out which build it opens as it opens it, and
// downloads nothing before.
internal sealed class LatestPageBuildWriter : IPageModuleBuildWriter
{
    private readonly string _name;

    /// <param name="name">What the page's host calls the build.</param>
    public LatestPageBuildWriter(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _name = name;
    }

    public PageModuleBuild Write(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new("", _name, [], BrowserHostSource.ReadLatestStartup);
    }
}
