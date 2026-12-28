// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Constants.NonNullBlocks;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

internal static class NonNullValueFlowFactory
{
    public static INonNullValueFlow Create(ICalledMethodResolver calls, IStackEffectResolver effects) =>
        new NonNullValueFlow(new NonNullSlotFinder(), new NonNullBlockReader(calls, effects, new NonNullNeedsResolver(), new BoxedStructReader(new NullableTypeResolver())));
}
