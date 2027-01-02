// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

internal sealed class SharedRegionDecider : ISharedRegionDecider
{
    public bool Share(CilMethodBody body, int one, int other)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.ExceptionRegions.All(region =>
            region.Protects(one) == region.Protects(other) && region.Handles(one) == region.Handles(other));
    }
}
