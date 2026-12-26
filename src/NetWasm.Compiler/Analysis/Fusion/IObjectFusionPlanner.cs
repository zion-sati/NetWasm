// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectFusionPlanner
{
    // The calls the allocation's object is passed to, when every other use of it is one object replacement accepts and
    // each call's callee does no more with it; default where any use is not. Empty where the object is passed to none.
    ImmutableArray<ObjectCall> Plan(ObjectReplacementMethod method, ReplaceableAllocation allocation);
}
