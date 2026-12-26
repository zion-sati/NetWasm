// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>
/// Bounds equal when their conjunctions name the same types in the same order: they then admit the same receivers. A
/// bound's own equality compares its array of types by reference, so the bounds two calls gain are never equal by it.
/// </summary>
internal sealed class FlowBoundTypesComparer : IEqualityComparer<FlowBound>
{
    public static FlowBoundTypesComparer Instance { get; } = new();

    public bool Equals(FlowBound? x, FlowBound? y) =>
        ReferenceEquals(x, y) || x is not null && y is not null && TypeSequenceComparer.Instance.Equals(x.Types, y.Types);

    public int GetHashCode([DisallowNull] FlowBound obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return TypeSequenceComparer.Instance.GetHashCode(obj.Types);
    }
}
