// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

// The test a block ends in, of values loaded for it alone: the loads, in the order they run, and what the branch tests of
// them. The body has the first load at First and the branch at Branch, with only the other load and nops between.
internal sealed record BlockTest(ImmutableArray<CilInstruction> Loads, BranchOrder Order, int First, int Branch);
