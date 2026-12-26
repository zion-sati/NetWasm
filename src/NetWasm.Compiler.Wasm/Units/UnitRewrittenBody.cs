// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A function body with some of its integers written anew, and where each of those is now.</summary>
internal readonly record struct UnitRewrittenBody(byte[] Body, ImmutableArray<(int Offset, int Length)> Places);
