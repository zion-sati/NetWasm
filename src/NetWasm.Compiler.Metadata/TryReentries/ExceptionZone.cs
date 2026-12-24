// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

// A try, a handler or a filter: the offsets from its start up to, not including, its end.
internal readonly record struct ExceptionZone(int Start, int End, ExceptionZoneKind Kind)
{
    public CodeRange Range => new(Start, End);

    public static ExceptionZone TryOf(CilExceptionRegion region) =>
        new(region.TryOffset, region.TryOffset + region.TryLength, ExceptionZoneKind.Try);

    public static ExceptionZone HandlerOf(CilExceptionRegion region) =>
        new(region.HandlerOffset, region.HandlerOffset + region.HandlerLength, ExceptionZoneKind.Handler);

    public static ExceptionZone? FilterOf(CilExceptionRegion region) =>
        region.FilterOffset is int filter ? new(filter, region.HandlerOffset, ExceptionZoneKind.Filter) : null;

    public static IEnumerable<ExceptionZone> AllOf(CilExceptionRegion region)
    {
        yield return TryOf(region);
        yield return HandlerOf(region);
        if (FilterOf(region) is { } filter) yield return filter;
    }

    public bool Holds(int offset) => Start <= offset && offset < End;

    public bool Covers(CodeRange code) => Start <= code.Start && code.End <= End;
}
