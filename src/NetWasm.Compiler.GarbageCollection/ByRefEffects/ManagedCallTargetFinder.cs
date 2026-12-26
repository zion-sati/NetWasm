// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

internal sealed class ManagedCallTargetFinder : IManagedCallTargetFinder
{
    public IReadOnlyCollection<string>? Find(ByRefBodyRequest request, CilInstruction instruction, ManagedCall call)
    {
        if (instruction.Operation == CilOperation.CallVirtual)
        {
            var dispatchKey = $"{request.Identity}@{instruction.Offset:x8}";
            return request.DispatchCallSites.TryGetValue(dispatchKey, out var dispatch) &&
                   !dispatch.Targets.IsEmpty && !dispatch.OpenReceivers
                ? [.. dispatch.Targets.Select(target => target.Method.CanonicalName)]
                : null;
        }
        if (call.Identity is { } identity && request.Bodies.Contains(identity))
        {
            return [identity];
        }
        return request.DirectIdentities.TryGetValue(call.Definition.Key, out var direct) ? [direct] : null;
    }
}
