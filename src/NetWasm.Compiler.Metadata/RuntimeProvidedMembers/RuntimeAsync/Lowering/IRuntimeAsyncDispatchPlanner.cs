// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncDispatchPlanner
{
    // How the lowered body reaches the resume points of its awaits.
    RuntimeAsyncDispatchPlan Plan(
        CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites, IReadOnlyDictionary<int, CilBodyLabel> labels);
}
