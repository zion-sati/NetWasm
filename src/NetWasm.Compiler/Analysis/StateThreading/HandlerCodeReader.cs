// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Handlers nest or follow each other, so the furthest end of those that started tells whether one is open.
internal sealed class HandlerCodeReader : IHandlerCodeReader
{
    public ImmutableArray<bool> Read(CilMethodBody body, IEnumerable<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(offsets);
        var handlers = body.ExceptionRegions
            .Select(static region => (Start: region.FilterOffset ?? region.HandlerOffset, End: region.HandlerOffset + region.HandlerLength))
            .OrderBy(static handler => handler.Start).ToArray();
        var inside = ImmutableArray.CreateBuilder<bool>();
        var next = 0;
        var end = 0;
        foreach (var offset in offsets)
        {
            for (; next < handlers.Length && handlers[next].Start <= offset; next++) end = Math.Max(end, handlers[next].End);
            inside.Add(offset < end);
        }
        return inside.ToImmutable();
    }
}
