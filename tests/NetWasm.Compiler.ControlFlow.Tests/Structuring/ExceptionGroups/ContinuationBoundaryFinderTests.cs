// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Up to where each child's continuations may run.
public sealed class ContinuationBoundaryFinderTests
{
    [Fact]
    public void AChildsContinuationsEndAtTheNextChildInItsScopeOrAtTheScopesEnd()
    {
        var parent = Group(Finally(0, 6, 6, 3));
        var handler = new ExceptionScope(ExceptionScopeKind.Handler, 0, 6, 9);
        ExceptionGroupSource[] children = [Group(Finally(1, 1)), Group(Finally(3, 1)), Group(Finally(6, 1)), Group(Finally(8, 1))];
        var tree = Tree(parent, (children[0], Protected(parent)), (children[1], Protected(parent)), (children[2], handler), (children[3], handler));

        Assert.Equal([3, 6, 8, 9], new ContinuationBoundaryFinder().Find(tree, children));
    }

    [Fact]
    public void ChildrenThatStartTogetherShareTheirBoundary()
    {
        var parent = Group(Finally(0, 6));
        ExceptionGroupSource[] children = [Group(Finally(1, 1)), Group(Finally(1, 2)), Group(Finally(4, 1))];
        var tree = Tree(parent, [.. children.Select(child => (child, Protected(parent)))]);

        Assert.Equal([4, 4, 6], new ContinuationBoundaryFinder().Find(tree, children));
    }
}
