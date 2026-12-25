// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Layout;

/// <summary>A type whose Type object is static data: its canonical name and its number.</summary>
internal sealed record TypeObjectSubject(string Name, int TypeId);
