// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectFactoryCallFinder
{
    // The offsets of the calls whose callee returns an object it has just made, in the body's order, each together with
    // the ones that make its arguments.
    ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body);
}
