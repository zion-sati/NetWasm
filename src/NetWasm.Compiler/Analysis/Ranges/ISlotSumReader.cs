// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface ISlotSumReader
{
    // The slot's sum an operation on the values on top of the stack makes, or null for any other value. The kind is the result's.
    SlotSum? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack, CliValueKind kind);
}
