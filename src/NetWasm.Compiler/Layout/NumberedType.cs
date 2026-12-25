// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Layout;

/// <summary>A type to number: the id it was found with, its base type's, zero for none, and its canonical name.</summary>
internal readonly record struct NumberedType(int TypeId, int BaseTypeId, string Name);
