// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// A virtual call with a target that never collects (SafepointRootMap.IdleTargets) publishes for the other alone, and an
// inline string allocation for its fallback, unless a handler or a filter of this method could see the frame's roots when
// the call throws.
internal sealed class TargetPublicationClassifier : ITargetPublicationClassifier
{
    public bool Leaves(InstructionEmissionRequest request, CallEmissionKind kind)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = request.Context;
        var offset = request.Instruction.Offset;
        return context.MayDeferRoots && kind switch
        {
            CallEmissionKind.VirtualDispatch => context.RootMap.Safepoints.TryGetValue(offset, out var point) && !point.IdleTargets.IsEmpty,
            CallEmissionKind.RuntimeIntrinsic => context.StringAllocations.Contains(offset),
            _ => false,
        };
    }
}
