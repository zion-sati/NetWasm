// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IMetObjectFinder
{
    // The places every path to brings a new object of the same class, in the body's order.
    ImmutableArray<MetObject> Find(CilMethodBody body);
}
