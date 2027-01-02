// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal interface IWithheldArmFinder
{
    // A reached method's withheld arms, in the order of its blocks.
    ImmutableArray<WithheldArm> Find(ValueFlowMethod method, ValueFlowGraph graph);
}
