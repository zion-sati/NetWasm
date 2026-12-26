// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>A type's id, and the last id of the types numbered as derived from it; its own where none are.</summary>
public readonly record struct TypeNumber(int TypeId, int LastSubtypeId);
