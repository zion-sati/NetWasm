// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Finds a static method's calls of itself in tail position, by instruction index: `call` of the same instance, then `ret`.
internal interface ISelfTailCallFinder
{
    ImmutableArray<int> Find(CilMethodBody body);
}
