// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// By the zone tree when the zones nest, else by the zone sets.
internal sealed class ExceptionZoneIndexer(
    IExceptionZoneLister lister,
    IExceptionZoneBuilder nested,
    IExceptionZoneBuilder overlapping) : IExceptionZoneIndexer
{
    private readonly IExceptionZoneLister _lister = lister ?? throw new ArgumentNullException(nameof(lister));
    private readonly IExceptionZoneBuilder _nested = nested ?? throw new ArgumentNullException(nameof(nested));
    private readonly IExceptionZoneBuilder _overlapping = overlapping ?? throw new ArgumentNullException(nameof(overlapping));

    public ExceptionZoneIndex Index(CilMethodBody body)
    {
        var zones = _lister.List(body);
        return _nested.Build(body, zones) ?? _overlapping.Build(body, zones)!;
    }
}
