// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// Instructions Start..End computing one value of Type, using at most Height stack slots. Statics are the types whose
// initializers its reads may run, Receivers the slots whose objects its field reads may find null, Typed whether
// each such slot is declared as its field's type. Worth moving when it reads a field or an array element or tests a
// type.
internal sealed record InvariantRun(int Start, int End, CliTypeIdentity? Type, ImmutableHashSet<string> Statics,
    ImmutableHashSet<Slot> Receivers, int Height, bool Worth, bool ReadsFields, bool Typed)
{
    // Whether it reads an array element, which may be out of the array's bounds whatever is known of the array.
    public bool ReadsElements { get; init; }

    // The runs an operation computes its value from: where a run that reads an element may not move, they may.
    public ImmutableArray<InvariantRun> Operands { get; init; } = [];

    public static InvariantRun Leaf(int index, CliTypeIdentity? type) =>
        new(index, index, type, [], [], Height: 1, Worth: false, ReadsFields: false, Typed: true);

    // A run an enclosing loop moved, inside a loop it holds: one value, read from the local the run was moved to, which
    // nothing changes. It throws nothing and initializes nothing there.
    public static InvariantRun Moved(InvariantRun run) =>
        new(run.Start, run.End, run.Type, [], [], Height: 1, Worth: false, ReadsFields: false, Typed: true);
}
