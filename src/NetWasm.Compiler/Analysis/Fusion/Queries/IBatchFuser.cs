// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IBatchFuser
{
    BatchFusion Fuse(MethodInstanceModel method, CilMethodBody body, ImmutableArray<QueryCalls> batch, long maximumWalk);
}
