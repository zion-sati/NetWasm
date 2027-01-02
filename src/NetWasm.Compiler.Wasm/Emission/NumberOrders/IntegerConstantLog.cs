// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

// The integer constants of the method a worker emits: how many there are, and which of them hold a number of the program.
internal sealed class IntegerConstantLog : IIntegerConstantLog
{
    private readonly List<EmittedNumber> _numbers = [];

    internal int Count { get; private set; }

    internal ImmutableArray<EmittedNumber> Numbers => [.. _numbers];

    public void Add(NumberConstant? number)
    {
        if (number is not null) _numbers.Add(new(Count, number));
        Count++;
    }

    internal void Begin()
    {
        _numbers.Clear();
        Count = 0;
    }
}
