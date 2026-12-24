// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal sealed class SharedVirtualDispatchPlanner(ISharedVirtualDispatchPolicy policy) : ISharedVirtualDispatchPlanner
{
    private readonly ISharedVirtualDispatchPolicy _policy = policy ?? throw new ArgumentNullException(nameof(policy));

    public ImmutableArray<SharedVirtualDispatchPlan> Plan(IEnumerable<DispatchCallSiteModel> sites)
    {
        ArgumentNullException.ThrowIfNull(sites);
        return
        [
            .. sites
                .Where(_policy.Shares)
                .GroupBy(site => site.Declaration.CanonicalName, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new SharedVirtualDispatchPlan(
                    group.First().Declaration,
                    [.. group.SelectMany(site => site.Targets)
                        .DistinctBy(target => target.ReceiverType.CanonicalName, StringComparer.Ordinal)
                        .OrderBy(target => target.ReceiverType.CanonicalName, StringComparer.Ordinal)])),
        ];
    }
}
