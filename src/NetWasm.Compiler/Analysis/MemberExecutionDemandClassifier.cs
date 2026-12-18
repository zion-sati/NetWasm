// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class MemberExecutionDemandClassifier(IRuntimeIntrinsicRegistry intrinsics) : IMemberExecutionDemandClassifier
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));

    public RuntimeIntrinsic? Classify(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic is
            RuntimeIntrinsic.MemberExecuteMethod or
            RuntimeIntrinsic.DelegateDynamicInvoke or
            RuntimeIntrinsic.MemberReadField or
            RuntimeIntrinsic.MemberWriteField
            ? intrinsic
            : null;
    }
}
