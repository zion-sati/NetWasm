// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>The fields ValueType's Equals or GetHashCode reads for a struct, in the order it reads them.</summary>
public interface IStructComparisonPlanner
{
    ImmutableArray<ComparedStructField> Plan(CliTypeIdentity type, StructComparison comparison);
}
