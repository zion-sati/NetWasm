// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface INullOrObjectLocalFinder
{
    // The locals whose uses find the object that was made last, and never null.
    ImmutableArray<NullOrObjectLocal> Find(CilMethodBody body);
}
