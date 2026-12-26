// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

// The orders the emission of the method a worker emits took from numbers of the program.
internal sealed class NumberOrderLog : INumberOrderLog
{
    private readonly List<ImmutableArray<ProgramNumber>> _orders = [];

    internal ImmutableArray<ImmutableArray<ProgramNumber>> Orders => [.. _orders];

    public void Add(ImmutableArray<ProgramNumber> ordered) => _orders.Add(ordered);

    internal void Begin() => _orders.Clear();
}
