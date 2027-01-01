// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Copying a finally leaves its handler to exceptions alone, as a fault. One that no exception reaches goes.
internal sealed class UnreachedFaultFinallyCloner(
    IFinallyCloner finallies, IUnreachedHandlerFinder unreached, IExceptionRegionRemover regions) : IFinallyCloner
{
    private readonly IFinallyCloner _finallies = finallies ?? throw new ArgumentNullException(nameof(finallies));
    private readonly IUnreachedHandlerFinder _unreached = unreached ?? throw new ArgumentNullException(nameof(unreached));
    private readonly IExceptionRegionRemover _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        var copied = _finallies.Rewrite(body);
        if (ReferenceEquals(copied, body)) return body;
        var faults = _unreached.Find(copied).Where(static region => region.Kind == CilExceptionRegionKind.Fault).ToArray();
        return faults.Length == 0 ? copied : _regions.Remove(copied, faults);
    }
}
