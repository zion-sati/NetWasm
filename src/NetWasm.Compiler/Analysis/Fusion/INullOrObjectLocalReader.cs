// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface INullOrObjectLocalReader
{
    // The locals only null and one new object are stored in, in the order of the locals.
    ImmutableArray<NullOrObjectLocal> Read(CilMethodBody body);
}
