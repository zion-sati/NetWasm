// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal sealed class ExceptionZoneLister : IExceptionZoneLister
{
    public ImmutableArray<ExceptionZone> List(CilMethodBody body)
    {
        var zones = ImmutableArray.CreateBuilder<ExceptionZone>();
        foreach (var tryRange in body.ExceptionRegions
                     .Select(region => (region.TryOffset, region.TryLength))
                     .Distinct())
        {
            zones.Add(new(
                ExceptionZoneKind.Try,
                tryRange.TryOffset,
                checked(tryRange.TryOffset + tryRange.TryLength),
                tryRange.TryOffset,
                tryRange.TryLength));
        }
        for (var index = 0; index < body.ExceptionRegions.Length; index++)
        {
            var region = body.ExceptionRegions[index];
            if (region.FilterOffset is int filterOffset)
            {
                zones.Add(new(
                    ExceptionZoneKind.Filter,
                    filterOffset,
                    region.HandlerOffset,
                    index,
                    0));
            }
            zones.Add(new(
                // Validate has already rejected unknown kinds. The remaining
                // enum values map to handler zone values, with the two catch
                // forms sharing one zone kind.
                (ExceptionZoneKind)(2 + Math.Max(0, (int)region.Kind - 1)),
                region.HandlerOffset,
                checked(region.HandlerOffset + region.HandlerLength),
                index,
                1));
        }
        return zones.ToImmutable();
    }
}
