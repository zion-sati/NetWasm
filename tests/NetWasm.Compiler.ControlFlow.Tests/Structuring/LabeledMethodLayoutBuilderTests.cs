// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class LabeledMethodLayoutBuilderTests
{
    private readonly RecordingNestedRanges _ranges = new();
    private readonly Groups _groups = new() { Built = [DraftOf(Group(Finally(2, 3)))] };

    // The code holds the groups with their continuations' code, which the ones built before it do not have.
    [Fact]
    public void TheMethodIsOneRangeAndItsGroupsAreThoseItPlaces()
    {
        var placed = _groups.Built[0] with { NormalContinuations = [new(6, Code(6))] };
        _groups.Collected = [placed, DraftOf(Group(Finally(3, 1)))];

        var layout = Builder().Build(State().Validated);

        Assert.Equal((0, MethodEnd, "2"), Assert.Single(_ranges.Ranges));
        Assert.Same(_groups.Searched, layout.Body);
        Assert.Same(placed, Assert.Single(layout.Groups));
    }

    [Fact]
    public void ItsPartsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("exceptionGroups", () => new LabeledMethodLayoutBuilder(null!, _ranges, _groups));
        Assert.Throws<ArgumentNullException>("ranges", () => new LabeledMethodLayoutBuilder(_groups, null!, _groups));
        Assert.Throws<ArgumentNullException>("groups", () => new LabeledMethodLayoutBuilder(_groups, _ranges, null!));
        Assert.Throws<ArgumentNullException>("validated", () => Builder().Build(null!));
    }

    private LabeledMethodLayoutBuilder Builder() => new(_groups, _ranges, _groups);

    private sealed class Groups : IExceptionGroupStructurer, IExceptionGroupCollector
    {
        public ImmutableArray<StructuredExceptionGroupDraft> Built { get; init; }

        public ImmutableArray<StructuredExceptionGroupDraft> Collected { get; set; } = [];

        public StructuredSequenceDraft? Searched { get; private set; }

        public ImmutableArray<StructuredExceptionGroupDraft> Structure(
            ControlFlowStructuringState state, ImmutableArray<CilExceptionRegion> regions) => Built;

        public ImmutableArray<StructuredExceptionGroupDraft> Collect(StructuredMethodDraft method)
        {
            Searched = method.Body;
            return Collected;
        }
    }
}
