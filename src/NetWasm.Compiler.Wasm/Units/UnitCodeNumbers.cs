// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// What a compiled body takes of the program's numbers: the constants made of them, in the body's order, and the numbers its
/// emission had ordered, each time in their order.
/// </summary>
internal sealed record UnitCodeNumbers(ImmutableArray<UnitNumberPlace> Places, ImmutableArray<ImmutableArray<ProgramNumber>> Orders)
{
    public static UnitCodeNumbers None { get; } = new([], []);

    public bool IsEmpty => Places.IsEmpty && Orders.IsEmpty;
}
