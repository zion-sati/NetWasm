// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class RemovedTypeFinderFactory : IRemovedTypeFinderFactory
{
    public IRemovedTypeFinder Create(EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var edited = request.Options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal);
        return new RemovedTypeFinder(edited, request.Metadata.Types.Where(type => edited.Contains(type.Key.Assembly.Name))
            .Select(static type => (type.Key.Assembly.Name, type.FullName)).ToHashSet());
    }
}
