// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The clauses of a group.
public sealed class ExceptionClauseBuilderTests
{
    private readonly RecordingNestedRanges _ranges = new();

    [Fact]
    public void EachClausePlacesTheGroupsInItsHandlerAndFilter()
    {
        var parent = Group(Filter(0, 1, filter: 1, handler: 3, handlerLength: 2), Filter(0, 1, filter: 5, handler: 7, handlerLength: 2));
        var (inFilter, inHandler, inSecond, inTry) = (Group(Finally(1, 1)), Group(Finally(3, 1)), Group(Finally(7, 1)), Group(Finally(0, 1, 9)));
        var tree = Tree(parent, (inTry, Protected(parent)), (inFilter, new(ExceptionScopeKind.Filter, 0, 1, 3)),
            (inHandler, new(ExceptionScopeKind.Handler, 0, 3, 5)), (inSecond, new(ExceptionScopeKind.Handler, 1, 7, 9)));

        var clauses = new ExceptionClauseBuilder(_ranges, new EndFinallyPlacer()).Build(Inputs(tree), parent, Drafts(inFilter, inHandler, inSecond, inTry));

        Assert.Equal(parent.Regions, clauses.Select(clause => clause.Region));
        Assert.Equal([(3, 2, "3"), (1, 2, "1"), (7, 2, "7"), (5, 2, "")], _ranges.Ranges);
        Assert.Equal(Code(3).Regions, clauses[0].HandlerBody.Regions);
        Assert.Equal(Code(1).Regions, clauses[0].FilterBody!.Regions);
    }

    // Only a finally or fault handler is left by falling out of its end.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, true)]
    [InlineData(CilExceptionRegionKind.Fault, true)]
    [InlineData(CilExceptionRegionKind.Catch, false)]
    public void AFinallysHandlerEndsWithItsEndfinally(CilExceptionRegionKind kind, bool placed)
    {
        var parent = Group(Finally(0, 1) with { Kind = kind });
        var ranges = new EndsFirst();

        var clause = Assert.Single(new ExceptionClauseBuilder(ranges, new EndFinallyPlacer()).Build(Inputs(Tree(parent)), parent, Drafts()));

        Assert.Equal(placed, !ReferenceEquals(ranges.Body, clause.HandlerBody));
        Assert.Null(clause.FilterBody);
    }

    // An if that ends the handler on one arm and goes on after it on the other.
    private sealed class EndsFirst : INestedGroupRangeStructurer
    {
        private static readonly BasicBlock Condition = new(0, 0, []);
        private static readonly BasicBlock End = new(1, 1, [new(1, 2, CilOperation.EndFinally, new CilOperand.None())]);

        public StructuredSequenceDraft Body { get; } = new([
            new StructuredIfDraft(Condition, new([new StructuredBlockDraft(End)]), StructuredSequenceDraft.Empty),
            new StructuredBlockDraft(End)]);

        public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int offset, int length,
            IReadOnlyList<StructuredExceptionGroupDraft> groups) => Body;
    }
}
