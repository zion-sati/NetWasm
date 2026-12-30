// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IQueryCallReader
{
    // The queries of the body there may be a fusion for, in the body's order.
    ImmutableArray<QueryCalls> Read(CilMethodBody body);
}
