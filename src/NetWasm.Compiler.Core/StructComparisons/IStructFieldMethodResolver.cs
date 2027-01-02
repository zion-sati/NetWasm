// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>The core library's method that asks a field's own Equals or GetHashCode, given the field's address.</summary>
public interface IStructFieldMethodResolver
{
    MethodInstanceModel Resolve(ComparedStructField field, StructComparison comparison);
}
