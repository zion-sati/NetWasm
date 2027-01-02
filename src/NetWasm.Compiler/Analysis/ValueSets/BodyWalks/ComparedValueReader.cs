// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal sealed class ComparedValueReader(IValueComparisonReader comparisons) : IComparedValueReader
{
    private readonly IValueComparisonReader _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public ComparedValue? Read(ValueWalk walk, CilOperation operation)
    {
        ArgumentNullException.ThrowIfNull(walk);
        var second = walk.Pop();
        var first = walk.Pop();
        if (second.Constant is { } right) return new(first, _comparisons.Read(operation, right)!.Value);
        return first.Constant is { } left
            ? new(second, _comparisons.Read(operation, left, constantIsFirst: true)!.Value)
            : null;
    }
}
