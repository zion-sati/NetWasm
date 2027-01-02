// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The pure calls another classifier finds, and Unsafe's address arithmetic, which every span element access makes: it
// computes a reference from its arguments, reading and writing no memory.
internal sealed class PureAddressCallClassifier(IPureMathCallClassifier calls, IRuntimeIntrinsicRegistry intrinsics) : IPureMathCallClassifier
{
    private readonly IPureMathCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool IsPure(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _calls.IsPure(method) || _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic is
            RuntimeIntrinsic.UnsafeAdd or RuntimeIntrinsic.UnsafeAddByteOffset or RuntimeIntrinsic.UnsafeByteOffset or
            RuntimeIntrinsic.UnsafeAs or RuntimeIntrinsic.UnsafeAsRef or RuntimeIntrinsic.UnsafeAsRefManaged or
            RuntimeIntrinsic.UnsafeNullRef or RuntimeIntrinsic.UnsafeIsAddressGreaterThan or RuntimeIntrinsic.UnsafeSizeOf;
    }
}
