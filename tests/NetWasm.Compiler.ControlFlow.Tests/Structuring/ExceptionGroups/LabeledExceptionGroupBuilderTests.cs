// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

public sealed class LabeledExceptionGroupBuilderTests
{
    private readonly RecordingNestedRanges _ranges = new();
    private readonly RecordingClauses _clauses = new();

    [Fact]
    public void AGroupsTryIsOneRangeWithTheGroupsInIt()
    {
        var parent = Group(Finally(1, 4, handler: 5, handlerLength: 3));
        var inTry = Group(Finally(2, 1));
        var inHandler = Group(Finally(6, 1));
        var handler = new ExceptionScope(ExceptionScopeKind.Handler, 0, 5, 8);
        var inputs = Inputs(Tree(parent, (inTry, Protected(parent)), (inHandler, handler)),
            leaves: [(parent, [9, 8]), (inTry, [4]), (inHandler, [])]);

        var recursion = new HeapRecursion<StructuredExceptionGroupDraft>();
        var draft = recursion.Run(new LabeledExceptionGroupBuilder(_ranges, _clauses).Build(inputs, parent, MethodEnd, recursion));

        Assert.Equal([(2, 1, ""), (6, 1, ""), (1, 4, "2")], _ranges.Ranges);
        Assert.Equal(["2 with ", "6 with ", "1 with 2,6"], _clauses.Built);
        Assert.Equal((1, 4), (draft.TryOffset, draft.TryLength));
        Assert.Equal(Code(1).Regions, Assert.IsType<StructuredExceptionCodeDraft>(Assert.Single(draft.ProtectedParts)).Body.Regions);
        Assert.Equal([9, 8], draft.NormalContinuations.Select(continuation => continuation.TargetOffset));
        Assert.All(draft.NormalContinuations, continuation => Assert.Empty(continuation.Body.Regions));
    }

    [Fact]
    public void ItsPartsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("ranges", () => new LabeledExceptionGroupBuilder(null!, _clauses));
        Assert.Throws<ArgumentNullException>("clauses", () => new LabeledExceptionGroupBuilder(_ranges, null!));
    }

    private sealed class RecordingClauses : IExceptionClauseBuilder
    {
        public List<string> Built { get; } = [];

        public ImmutableArray<StructuredExceptionClauseDraft> Build(ExceptionGroupInputs inputs, ExceptionGroupSource group,
            IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built)
        {
            Built.Add($"{group.TryOffset} with {string.Join(",", built.Values.Select(child => child.TryOffset))}");
            return [];
        }
    }
}
