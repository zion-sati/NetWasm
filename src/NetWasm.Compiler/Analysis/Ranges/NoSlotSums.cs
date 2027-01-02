// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

// Leaves every sum a value of its own.
internal sealed class NoSlotSums : ISlotSumReader
{
    public static NoSlotSums Instance { get; } = new();

    private NoSlotSums()
    {
    }

    public SlotSum? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack, CliValueKind kind) => null;
}
