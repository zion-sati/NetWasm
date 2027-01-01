// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

// Where a parameter's address is pushed, by the ldarga and each dup, and the field load that takes each of them.
internal readonly record struct ParameterFieldLoads(ImmutableArray<int> Addresses, ImmutableArray<int> Loads)
{
    public static ParameterFieldLoads None { get; } = new([], []);
}
