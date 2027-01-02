// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayAddressInductionWriter
{
    // The body rewritten without the data references whose first access is among `skipped`, or null when no loop qualifies.
    ArrayAddressInduction? Write(CilMethodBody body, ImmutableHashSet<int> skipped);
}
