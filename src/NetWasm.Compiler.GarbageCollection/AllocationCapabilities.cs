// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// The methods that may collect at all, and of them the ones that may collect and then return to their caller. A call to
// one that collects only on its way to throwing needs its caller's roots only where a handler there reads them.
public sealed record AllocationCapabilities(
    ImmutableHashSet<EntityKey> Methods,
    ImmutableHashSet<string> ConstructedMethods)
{
    public ImmutableHashSet<EntityKey> ReturnsAfterCollecting { get; init; } = [];

    public ImmutableHashSet<string> ConstructedReturnsAfterCollecting { get; init; } =
        ImmutableHashSet<string>.Empty.WithComparer(StringComparer.Ordinal);
}
