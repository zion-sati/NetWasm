// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// The intrinsics whose emitters take a constrained call's receiver as the managed pointer to the value
// (EnumEqualsIntrinsicEmitter, EnumGetHashCodeIntrinsicEmitter, EnumCompareToIntrinsicEmitter,
// EnumHasFlagIntrinsicEmitter, EnumTypeCodeIntrinsicEmitter, ValueTypeEqualsIntrinsicEmitter,
// ValueTypeGetHashCodeIntrinsicEmitter); every other inherited method, intrinsic or not, takes the box.
internal sealed class ConstrainedReceiverIntrinsicChecker(IRuntimeIntrinsicRegistry intrinsics) : IConstrainedReceiverIntrinsicChecker
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Check(MethodDefinitionModel implementation) =>
        _intrinsics.TryGetIntrinsic(implementation.Key, out var intrinsic) && intrinsic is
            RuntimeIntrinsic.EnumEquals or RuntimeIntrinsic.EnumGetHashCode or RuntimeIntrinsic.EnumCompareTo or
            RuntimeIntrinsic.EnumHasFlag or RuntimeIntrinsic.EnumGetTypeCode or
            RuntimeIntrinsic.ValueTypeEquals or RuntimeIntrinsic.ValueTypeGetHashCode;
}
