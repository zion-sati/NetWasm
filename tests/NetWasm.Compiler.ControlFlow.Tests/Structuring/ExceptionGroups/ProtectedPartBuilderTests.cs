// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The parts of a group's protected code.
public sealed class ProtectedPartBuilderTests
{
    private readonly RecordingNestedRanges _ranges = new();

    [Fact]
    public void CodeWithNoNestedGroupIsOnePart()
    {
        var parent = Group(Finally(1, 5, 6, 2));
        var inHandler = Group(Finally(6, 1));

        var parts = Build(Inputs(Tree(parent, (inHandler, new(ExceptionScopeKind.Handler, 0, 6, 8)))), parent, inHandler);

        Assert.IsType<StructuredExceptionCodeDraft>(Assert.Single(parts));
        Assert.Equal([(1, 5, "")], _ranges.Ranges);
    }

    [Fact]
    public void OneRangePlacesItsNestedGroups()
    {
        var parent = Group(Finally(1, 5));
        var (first, second) = (Group(Finally(2, 1)), Group(Finally(4, 1)));
        var tree = Tree(parent, (first, Protected(parent)), (second, Protected(parent)));

        var parts = Build(Inputs(tree, oneRange: new HashSet<ExceptionGroupSource> { parent }), parent, first, second);

        Assert.Equal(1, ((StructuredLabelBranchDraft)Assert.Single(((StructuredExceptionCodeDraft)Assert.Single(parts)).Body.Regions)).TargetBlock);
        Assert.Equal([(1, 5, "2,4")], _ranges.Ranges);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void NestedGroupsArePartsAfterTheCodeBeforeTheFirst(int firstStart, bool codeBefore)
    {
        var parent = Group(Finally(1, 5));
        var (first, second) = (Group(Finally(firstStart, 1)), Group(Finally(4, 1)));

        var parts = Build(Inputs(Tree(parent, (first, Protected(parent)), (second, Protected(parent)))), parent, first, second);

        Assert.Equal(codeBefore ? [(1, 1, "")] : [], _ranges.Ranges);
        Assert.Equal(codeBefore, parts[0] is StructuredExceptionCodeDraft);
        Assert.Equal([firstStart, 4], parts.OfType<StructuredNestedExceptionGroupDraft>().Select(part => part.Group.TryOffset));
        Assert.Equal(codeBefore ? 3 : 2, parts.Length);
    }

    private StructuredExceptionPartDraft[] Build(ExceptionGroupInputs inputs, ExceptionGroupSource group, params ExceptionGroupSource[] built) =>
        [.. new ProtectedPartBuilder(_ranges).Build(inputs, group, Drafts(built))];
}
