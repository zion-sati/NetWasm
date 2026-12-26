// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// What a block does when it is entered at a point: the instructions left of it, and the offsets it goes to. Taken is
// where its last instruction, a conditional branch or a leave, branches; Next is where it goes otherwise, for which it
// holds no branch. Values and Stack are the state it leaves with, as a StatePoint has them. Decided is whether the state
// decided a branch.
internal sealed record StateStep(
    ImmutableArray<CilInstruction> Instructions, int? Taken, int? Next, ImmutableArray<int?> Values, ImmutableArray<int?> Stack,
    bool Decided);
