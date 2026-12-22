// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IValueFitProver
{
    // Whether the value in slot of the consumer's entry stack is known to hold only the values of the target type: from
    // the instruction that pushed it in the consumer's block (a constant, a narrowing conversion, a comparison, a load
    // or call of a type that fits, or a bitwise and, or or xor of such values), else, when known is given, from its range
    // across the paths that join before it.
    bool Fits(
        StackSlotProducers producers,
        CilMethodBody body,
        int consumer,
        int slot,
        NarrowIntegerType target,
        IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known);
}
