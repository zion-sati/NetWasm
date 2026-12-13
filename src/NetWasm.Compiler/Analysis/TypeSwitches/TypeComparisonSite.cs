// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A comparison of a Type value with typeof(Type) in a body: the indexes of the instructions that answering it false
// rewrites, in order, and what each becomes (a pop of the compared value, nothing, the answer, or a branch that is now
// always or never taken).
internal sealed record TypeComparisonSite(
    CliTypeIdentity Type,
    ImmutableArray<int> Indexes,
    ImmutableArray<CilInstruction> Unequal)
{
    // The index of the ldtoken that makes typeof(Type); the MaterializeType after it is the next instruction that does
    // something.
    public int Token { get; init; } = -1;

    // The index of the MaterializeType that makes typeof(Type) from the ldtoken's handle.
    public int Materialize { get; init; } = -1;

    // The index of the conditional branch that tests the comparison's answer, which the comparison's own block ends with;
    // -1 when the answer goes elsewhere.
    public int Branch { get; init; } = -1;

    // Whether that branch is taken when the types are equal.
    public bool TakenWhenEqual { get; init; }
}
