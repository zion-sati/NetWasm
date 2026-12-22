// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

// The value kinds on the stack above the expression's start, and the
// temporaries written on every path to this point.
internal sealed class ExpressionState(List<CliValueKind> stack, HashSet<int> assigned)
{
    public List<CliValueKind> Stack { get; } = stack;
    public HashSet<int> Assigned { get; } = assigned;

    internal ExpressionState Copy() => new([.. Stack], [.. Assigned]);

    internal bool Matches(ExpressionState other) => Stack.SequenceEqual(other.Stack);

    // Where two paths meet, a temporary counts as written only when both wrote it.
    internal ExpressionState Meet(ExpressionState other) => new([.. Stack], [.. Assigned.Intersect(other.Assigned)]);
}
