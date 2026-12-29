// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

internal interface IDeclaredClassCallFinder
{
    // The calls whose own method makes an object, in order.
    ImmutableArray<DeclaredClassCall> Find(CilMethodBody body);
}
