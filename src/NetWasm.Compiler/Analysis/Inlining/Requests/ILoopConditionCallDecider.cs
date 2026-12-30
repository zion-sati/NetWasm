// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal interface ILoopConditionCallDecider
{
    // Whether a branch right after the call, past nops, goes by the call's result and decides whether a loop goes round again,
    // as a foreach's MoveNext does: a backward brtrue, or a branch out of one of the loops (LoopSpans) the call is in, which
    // is how a loop that tests at its top ends.
    bool ConditionsLoop(CilMethodBody body, ImmutableArray<(int Start, int End)> loops, int call);
}
