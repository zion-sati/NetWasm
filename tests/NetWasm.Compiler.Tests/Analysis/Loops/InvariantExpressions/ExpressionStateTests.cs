// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class ExpressionStateTests
{
    [Fact]
    public void CopiesMatchesAndMeets()
    {
        var state = new ExpressionState([CliValueKind.I4], [1, 2]);
        var copy = state.Copy();
        copy.Stack.Add(CliValueKind.F8);
        copy.Assigned.Add(3);

        Assert.Equal([CliValueKind.I4], state.Stack);
        Assert.Equal([1, 2], state.Assigned.Order());
        Assert.False(state.Matches(copy));
        Assert.True(state.Matches(new([CliValueKind.I4], [])));
        // A temporary counts as written only where both paths wrote it.
        Assert.Equal([2], state.Meet(new([CliValueKind.I4], [2, 5])).Assigned);
    }
}
