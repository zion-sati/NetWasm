// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

/// <summary>One of several things in the order of their numbers, and how its number compares with that of the one before.</summary>
internal readonly record struct OrderedNumber<T>(T Item, NumberStep Step)
{
    // The number it was ordered by, which can take a lookup to ask for again.
    public ProgramNumber Number { get; init; }
}

internal enum NumberStep
{
    // The first of all, or a number at least two above the one before.
    Apart,
    // The number right after the one before.
    Next,
    Same,
}
