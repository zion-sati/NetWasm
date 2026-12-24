// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

// Only the division intrinsic, which works on its operands' values.
internal sealed class ByRefCallPurityDecider(IRuntimeIntrinsicRegistry intrinsics) : IByRefCallPurityDecider
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Decide(ManagedByRefAggregatePromotionRequest request, CilInstruction instruction) =>
        request.CallSites.TryGetValue(new ManagedCallSiteKey(request.Caller, instruction.Offset), out var callSite) &&
        callSite.Operation == ManagedCallOperation.Direct &&
        _intrinsics.TryGetIntrinsic(callSite.Target.Definition.Key, out var intrinsic) &&
        intrinsic == RuntimeIntrinsic.IntegerDivRem;
}
