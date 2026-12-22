// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal sealed class ExceptionRegionPlacementValidator : IExceptionRegionPlacementValidator
{
    public void Validate(CilMethodBody body, ExceptionZoneIndex zones)
    {
        // No region starts inside a filter, as CoreCLR's JIT refuses a protected block within one: a filter is
        // straight-line code to its endfilter, so a try there could only end by throwing.
        foreach (var region in body.ExceptionRegions)
        {
            if (zones.InFilter(region.TryOffset) || zones.InFilter(region.HandlerOffset))
            {
                throw ExceptionRegionDiagnostics.Invalid(body, region.TryOffset, "exception region appears within an exception filter");
            }
        }
    }
}
