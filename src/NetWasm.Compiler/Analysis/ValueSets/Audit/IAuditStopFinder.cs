// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

internal interface IAuditStopFinder
{
    // The bodies with code the run found nothing to run.
    ImmutableArray<AuditedBody> Find(ImmutableArray<ManagedMethodBody> bodies, ValueFlowResult found);
}
