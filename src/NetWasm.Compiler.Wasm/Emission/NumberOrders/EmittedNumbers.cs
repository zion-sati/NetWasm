// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

/// <summary>
/// What a function's body depends on the program's numbers for: how many integer constants it has, which of them are made of
/// numbers, in the body's order, and the numbers its emission had ordered, each time in their order.
/// </summary>
internal sealed record EmittedNumbers(int Constants, ImmutableArray<EmittedNumber> Numbers, ImmutableArray<ImmutableArray<ProgramNumber>> Orders)
{
    public static EmittedNumbers None { get; } = new(0, [], []);
}
