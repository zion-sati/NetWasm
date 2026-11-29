// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// The classifier takes a group's nested groups in try order, as ExceptionGroupStructurer gives them; out of order, it
// fails at once rather than place blocks in the wrong part.
public sealed class NestedFlowClassifierTests
{
    [Fact]
    public void NestedGroupsOutOfTryOrderAreRejected()
    {
        var state = ControlFlowStructuringStateTestFactory.Create();
        var source = new ExceptionGroupSource(0, 10, []);
        ExceptionGroupSource[] children = [new(6, 2, []), new(2, 2, [])];

        Assert.Throws<InvalidOperationException>(() => new NestedFlowClassifier().Classify(state, source, children));
    }
}
