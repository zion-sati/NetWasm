// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IKeptLayoutMatcher
{
    // Whether two kept answers about a type's or field's layout (UnitKeptLayouts) lay its objects out alike.
    bool Match(UnitQueryKind kind, ReadOnlyMemory<byte> first, ReadOnlyMemory<byte> second);
}
