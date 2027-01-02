// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

/// <summary>Orders things by their numbers, and records each order of more than one for the compiled method that depends on it.</summary>
internal sealed class RecordingProgramNumberOrderer(IProgramNumberOrderer inner, INumberOrderLog log) : IProgramNumberOrderer
{
    private readonly IProgramNumberOrderer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly INumberOrderLog _log = log ?? throw new ArgumentNullException(nameof(log));

    public ImmutableArray<OrderedNumber<T>> Order<T>(IEnumerable<T> items, Func<T, ProgramNumber> number)
    {
        var ordered = _inner.Order(items, number);
        if (ordered.Length > 1)
        {
            var numbers = ImmutableArray.CreateBuilder<ProgramNumber>(ordered.Length);
            foreach (var entry in ordered) numbers.Add(entry.Number);
            _log.Add(numbers.MoveToImmutable());
        }
        return ordered;
    }
}
