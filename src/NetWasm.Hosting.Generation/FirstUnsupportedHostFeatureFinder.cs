// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Asks several finders in turn, and gives the first answer.</summary>
public sealed class FirstUnsupportedHostFeatureFinder : IUnsupportedHostFeatureFinder
{
    private readonly ImmutableArray<IUnsupportedHostFeatureFinder> _finders;

    public FirstUnsupportedHostFeatureFinder(ImmutableArray<IUnsupportedHostFeatureFinder> finders)
    {
        if (finders.IsDefault) throw new ArgumentException("The finders are required.", nameof(finders));
        _finders = finders;
    }

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _finders.Select(finder => finder.Find(request)).FirstOrDefault(found => found is not null);
    }
}
