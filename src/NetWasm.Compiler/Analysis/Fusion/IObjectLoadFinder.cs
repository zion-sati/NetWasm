// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectLoadFinder
{
    // The loads of the objects to follow through a body, from locals or arguments nobody has the address of.
    IEnumerable<ObjectLoad> Find(CilMethodBody body);
}

// A load, and the stores to the local it reads.
internal readonly record struct ObjectLoad(int Load, ImmutableArray<int> Stores);
