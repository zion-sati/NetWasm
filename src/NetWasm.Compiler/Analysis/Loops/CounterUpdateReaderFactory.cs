// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class CounterUpdateReaderFactory
{
    public static ICounterUpdateReader Rising() => new UpdateBeforeConditionReader(new CounterUpdateParser(), CilOperation.Add);

    public static ICounterUpdateReader FallingBeforeCondition() =>
        new UpdateBeforeConditionReader(new CounterUpdateParser(), CilOperation.Subtract);

    public static ICounterUpdateReader FallingFirst() => new UpdateAtHeadReader(new CounterUpdateParser());
}
