// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A shared function has the cases of the calls it serves. One that has an intrinsic among its answers has them in place.
internal sealed class VirtualCallCaseFinder(ISharedVirtualDispatchPolicyFactory policies) : ITypeCaseFinder
{
    private readonly ISharedVirtualDispatchPolicyFactory _policies = policies ?? throw new ArgumentNullException(nameof(policies));

    public IEnumerable<TypeCase> Find(IReadOnlyList<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(intrinsics);
        var policy = _policies.Create(intrinsics);
        var shared = new Dictionary<string, MethodInstanceModel>(StringComparer.Ordinal);
        var inPlace = new List<DispatchCallSiteModel>();
        // A large program has far more calls than methods called, and nearly all of them share their cases.
        foreach (var site in sites.Values)
        {
            if (site.SharesObjectDispatch || site.Declaration.Definition.IsFinal) continue;
            if (policy.Shares(site)) shared.TryAdd(site.Declaration.CanonicalName, site.Declaration);
            else inPlace.Add(site);
        }

        return shared.Values.Select(static declaration => new TypeCase(UnitTypeCaseReason.SharedVirtualCall, declaration, null)).Concat(InPlace(methods, inPlace));
    }

    private static IEnumerable<TypeCase> InPlace(IReadOnlyList<ManagedMethodBody> methods, List<DispatchCallSiteModel> sites)
    {
        if (sites.Count == 0) return [];
        var callers = sites.ToLookup(static site => site.Caller, StringComparer.Ordinal);
        return methods.SelectMany(method => callers[method.Method.CanonicalName]
            .Where(site => method.Body.Instructions.Any(instruction => instruction.Offset == site.IlOffset && instruction.Operation == CilOperation.CallVirtual))
            .Select(site => new TypeCase(UnitTypeCaseReason.VirtualCall, site.Declaration, method.Method)));
    }
}
