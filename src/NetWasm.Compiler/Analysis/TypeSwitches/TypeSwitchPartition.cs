// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A body's comparisons with typeof and the code each guards. Each comparison has a group: its own typeof(X), and the
// region its equal edge guards, when it has one, less the regions of the comparisons inside it. Groups: each group's
// comparison and the group it lies in (-1 for none), in the body's order. Instructions: the group of each instruction,
// by index, numbered from 1, with 0 for the code outside every group (ReachabilityInstructionRequest.Groups).
internal sealed record TypeSwitchPartition(
    ImmutableArray<TypeSwitchPartition.Group> Groups,
    ImmutableArray<int> Instructions)
{
    internal sealed record Group(TypeComparisonSite Site, int Parent);
}
