// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis;

// The ranges of the 32- and 64-bit integers a method's locals, arguments and
// evaluation stack hold at its instructions, found by running the method over
// ranges: constants, loads and stores, arithmetic that cannot wrap, divisions,
// masks and shifts, conversions between integer sizes, and each conditional
// branch narrowing the slots it compares on the edge it takes, a comparison's
// result among them: a branch on `a < b`, on its opposite `(a < b) == 0`, or
// on either joined to a zero with `|` or to a one with `&`, as a folded
// platform check leaves the test it was joined to, narrows a and b as a
// branch that compared them would. A slot is
// followed when it is an integer no wider than 64 bits whose address the
// method never takes and that no handler stores, since a finally a leave runs
// is not on the path to the leave's target. Anything else pushes an integer
// that may hold any value of its size. A loop head whose ranges keep growing
// around the loop widens them, first to the nearest bound another range at the
// head has, as a counter's to the quotient it is tested against, then to its
// size's limits, so the analysis ends; what enters a loop from outside joins
// without widening, so an outer counter keeps its bounds inside an inner loop.
// A handler starts with every slot holding any value of its type.
internal interface IIntegerRangeAnalysis
{
    // The ranges of the stack values each of the given instructions starts with, top last.
    IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets);
}
