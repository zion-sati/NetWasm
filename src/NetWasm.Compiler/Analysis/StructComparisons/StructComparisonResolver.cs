// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Analysis.StructComparisons;

internal sealed class StructComparisonResolver(IRuntimeIntrinsicRegistry intrinsics) : IStructComparisonResolver
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public StructComparison? Resolve(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return !_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) || !RuntimeIntrinsicKinds.DependsOnReceiverType(intrinsic) ? null
            : intrinsic == RuntimeIntrinsic.ValueTypeEquals ? StructComparison.Equality : StructComparison.HashCode;
    }
}
