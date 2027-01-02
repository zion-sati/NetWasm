// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ValueSets;

// What following values through a program finds (VALUE_SET_REACHABILITY_DESIGN.md, stages V1 and V2): the values of its enum
// and bool fields, and the code no value reaches. Nothing in the program changes.
internal sealed record ValueSetReport(int Methods, long Instructions, ImmutableArray<ValueSetRun> Runs);

// One way of following the program: with every branch taken both ways, by enum and bool values, or by null too.
internal sealed record ValueSetRun(
    string Follows,
    int ReachedMethods,
    // The instructions of the blocks that can run, and of the reached methods' blocks that cannot.
    long RunningInstructions,
    long WithheldInstructions,
    int Nodes,
    int Edges,
    ImmutableArray<ValueSetField> Fields,
    ImmutableArray<ValueSetArm> WithheldArms,
    ImmutableArray<string> UnreachedMethods);

// A followed field's values, or why they are not known.
internal sealed record ValueSetField(string Field, string Values);

// A block a branch that runs would go to for a value that never comes, with the values that do.
internal sealed record ValueSetArm(string Method, int Offset, int Target, string Tested, string Needs);
