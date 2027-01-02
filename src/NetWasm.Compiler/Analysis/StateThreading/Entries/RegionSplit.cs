// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A protected block taken apart where it is entered: the parts take its place in this order, each protected one with a
// handler that does what the region's does. PartOf gives each block's part, by its place in Parts.
internal sealed record RegionSplit(
    ControlFlowGraph Graph, CilExceptionRegion Region, ImmutableArray<RegionPart> Parts, IReadOnlyDictionary<int, int> PartOf);
