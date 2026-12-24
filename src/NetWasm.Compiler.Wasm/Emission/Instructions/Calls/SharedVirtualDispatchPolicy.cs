// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal sealed class SharedVirtualDispatchPolicy(IRuntimeIntrinsicRegistry intrinsics) : ISharedVirtualDispatchPolicy
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Shares(DispatchCallSiteModel site)
    {
        ArgumentNullException.ThrowIfNull(site);
        return !site.SharesObjectDispatch && !site.Targets.IsDefault &&
            (site.OpenReceivers ? MayGainMethods(site) : HasManyMethods(site)) &&
            site.Targets.All(target => !_intrinsics.TryGetIntrinsic(target.Method.Definition.Key, out _));
    }

    private static bool HasManyMethods(DispatchCallSiteModel site) =>
        !site.RunsOneMethod && !site.Declaration.Definition.IsFinal &&
        site.Targets.Length >= SharedVirtualDispatch.MinimumTargets;

    // Every receiver of a final method runs it, a type added later too.
    private static bool MayGainMethods(DispatchCallSiteModel site) =>
        !site.Declaration.Definition.IsFinal || site.Targets.IsEmpty;
}
