// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class LabeledRangeStructurerTests
{
    private readonly Layouts _layouts = new() { Code = Code(3) };

    [Fact]
    public void ARangeHoldsItsBlocksAndTheFirstOneOfEachProtectedBlock()
    {
        var group = Clauses(Group(Finally(2, 2, handler: 5, handlerLength: 2)));

        var code = new LabeledRangeStructurer(_layouts).Structure(State(unreachable: 8), 1, 9, [group]);

        Assert.Same(_layouts.Code, code);
        Assert.Equal(1, _layouts.Range!.Entry);
        Assert.Equal([1, 2, 4, 7, 9], _layouts.Range.Blocks.Order());
        Assert.Same(group, Assert.Single(_layouts.Range.Groups).Value);
        Assert.Equal(2, Assert.Single(_layouts.Range.Groups).Key);
    }

    [Fact]
    public void AFiltersCodeIsTheProtectedBlocks()
    {
        new LabeledRangeStructurer(_layouts).Structure(
            State(), 0, 10, [Clauses(Group(Filter(1, 1, filter: 3, handler: 5, handlerLength: 2)))]);

        Assert.Equal([0, 1, 2, 7, 8, 9], _layouts.Range!.Blocks.Order());
    }

    [Fact]
    public void ARangeLabelsHaveNoFormForIsRejected()
    {
        _layouts.Code = null;

        var error = Assert.Throws<StructuredMethodValidationException>(() =>
            new LabeledRangeStructurer(_layouts).Structure(State(), 4, 2, []));

        Assert.Contains("IL_0004", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsPartsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("layouts", () => new LabeledRangeStructurer(null!));
        Assert.Throws<ArgumentNullException>("state", () => new LabeledRangeStructurer(_layouts).Structure(null!, 0, 1, []));
        Assert.Throws<ArgumentNullException>("groups", () => new LabeledRangeStructurer(_layouts).Structure(State(), 0, 1, null!));
    }

    private static StructuredExceptionGroupDraft Clauses(ExceptionGroupSource group) => DraftOf(group) with
    {
        Clauses = [.. group.Regions.Select(region => new StructuredExceptionClauseDraft(region, StructuredSequenceDraft.Empty, null))],
    };

    private sealed class Layouts : IReducibleControlFlowStructurer
    {
        public StructuredSequenceDraft? Code { get; set; }

        public StructuringRange? Range { get; private set; }

        public StructuredSequenceDraft? Structure(ValidatedControlFlowGraph validated, StructuringRange? range = null)
        {
            Range = range;
            return Code;
        }
    }
}
