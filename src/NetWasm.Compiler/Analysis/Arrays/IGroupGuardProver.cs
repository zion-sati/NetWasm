// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IGroupGuardProver
{
    // Which of these subtractions, the bound less a constant that a guard of several iterations at a time compares the
    // counter with, stay within int. Only there does a counter below the difference, plus that constant, lie below the bound,
    // as the proofs the iterations' accesses carry assume. The offsets are the subtractions'.
    ImmutableHashSet<int> Prove(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> subtractions);
}
