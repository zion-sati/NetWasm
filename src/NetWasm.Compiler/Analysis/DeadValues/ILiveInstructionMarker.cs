// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.DeadValues;

internal interface ILiveInstructionMarker
{
    // The instructions of the validated body that must stay, given where its stack values come from and go to; null when
    // every instruction stays.
    LiveInstructions? Mark(ValidatedControlFlowGraph validated, StackValueOrigins origins);
}

// By instruction index: whether the instruction stays, and whether a pop follows it to drop the value it pushes, which
// only instructions that go would have read.
internal sealed record LiveInstructions(ImmutableArray<bool> Live, ImmutableArray<bool> PopAfter);
