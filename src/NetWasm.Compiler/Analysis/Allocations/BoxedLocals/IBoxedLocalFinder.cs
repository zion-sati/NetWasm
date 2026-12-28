// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

internal interface IBoxedLocalFinder
{
    // In the order of their numbers.
    ImmutableArray<BoxedLocal> Find(CilMethodBody body);
}
