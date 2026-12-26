// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

internal interface IAuditStopInserter
{
    // The body, failing with a stop's message where its code would start.
    CilMethodBody Insert(CilMethodBody body, ImmutableArray<AuditStop> stops);
}
