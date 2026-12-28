// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>One field a struct's default comparison or hash code reads, at the end of the fields that lead to it.</summary>
public sealed record ComparedStructField(ImmutableArray<StructFieldStep> Path, CliTypeIdentity Type, FieldAnswer Answer);
