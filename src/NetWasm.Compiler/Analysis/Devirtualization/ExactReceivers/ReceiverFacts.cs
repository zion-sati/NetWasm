// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// What a method's receivers are known to hold, with the blocks and dominators its loads are ordered by.
internal sealed record ReceiverFacts(
    IReadOnlyDictionary<int, ExactLocal> Allocations,
    IReadOnlyDictionary<int, CliTypeIdentity> Arrays,
    IReadOnlyDictionary<int, int> Blocks,
    DominatorTree Dominators);
