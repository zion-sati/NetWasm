// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>What ValueType answers for a struct that does not override it.</summary>
public enum StructComparison
{
    Equality,
    HashCode,
}
