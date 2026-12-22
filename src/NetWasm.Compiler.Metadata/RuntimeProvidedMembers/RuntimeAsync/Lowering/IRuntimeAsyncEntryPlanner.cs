// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncEntryPlanner
{
    // Where the lowered body is entered, at its start and on the way to its resume points.
    RuntimeAsyncEntries Plan(
        CilMethodBody body,
        ImmutableArray<RuntimeAsyncPoint> points,
        ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> nestedRuns,
        IReadOnlyDictionary<int, CilBodyLabel> labels);
}
