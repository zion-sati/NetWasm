// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>One step from a struct to a field in it: the field, and which element of an inline array.</summary>
public readonly record struct StructFieldStep(FieldInstanceModel Field, int Element);
