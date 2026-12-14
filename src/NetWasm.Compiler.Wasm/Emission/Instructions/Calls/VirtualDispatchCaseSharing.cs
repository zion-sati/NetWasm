// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal interface IVirtualDispatchCaseSharing
{
    // Whether every target's code is the same, so one case serves every receiver.
    bool SharesOneCase(ImmutableArray<DispatchTargetModel> targets);
}

internal sealed class VirtualDispatchCaseSharing(IRuntimeIntrinsicRegistry intrinsics) : IVirtualDispatchCaseSharing
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics =
        intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool SharesOneCase(ImmutableArray<DispatchTargetModel> targets)
    {
        if (targets.IsDefaultOrEmpty) return false;
        var first = DispatchTargetCode.Of(targets[0], _intrinsics);
        foreach (var target in targets)
        {
            if (DispatchTargetCode.Of(target, _intrinsics) != first) return false;
        }
        return true;
    }
}

// The code a target runs: its method's, and its receiver's type where that code depends on it. A target's code depends
// on its receiver only where it reads a value type's fields or takes its payload address: the value type Equals and
// GetHashCode intrinsics, and a method a value type declares. Codes are only compared, so they keep their parts to
// themselves.
internal readonly record struct DispatchTargetCode
{
    private readonly string _method;
    private readonly CliTypeIdentity? _receiver;

    private DispatchTargetCode(string method, CliTypeIdentity? receiver) => (_method, _receiver) = (method, receiver);

    internal static DispatchTargetCode Of(DispatchTargetModel target, IRuntimeIntrinsicRegistry intrinsics) =>
        new(target.Method.CanonicalName, DependsOnReceiver(target, intrinsics) ? target.ReceiverType : null);

    private static bool DependsOnReceiver(DispatchTargetModel target, IRuntimeIntrinsicRegistry intrinsics) =>
        intrinsics.TryGetIntrinsic(target.Method.Definition.Key, out var intrinsic) &&
            RuntimeIntrinsicKinds.DependsOnReceiverType(intrinsic) ||
        target.ReceiverType.IsValueType && target.Method.DeclaringType.IsValueType;
}
