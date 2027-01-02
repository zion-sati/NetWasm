// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.Targets.TargetFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

public sealed class StructuredRegionValidatorTests
{
    private readonly Occurrences _occurrences = new();
    private readonly Transfers _transfers = new();
    private readonly StructuredRegionValidator _validator;
    private readonly StructuredMethod _method = Method(Return, Condition(0, 0));
    private readonly StructuredValidationScope _scope = new(null, 0, 0, []);

    public StructuredRegionValidatorTests() => _validator = new(_occurrences, _transfers);

    private static StructuredSequence Empty => StructuredSequence.Empty;

    private static StructuredSequence Some => Sequence(Code(0));

    [Fact]
    public void AConditionIsAConditionalBlock()
    {
        _validator.Validate(new StructuredIf(At(1), Empty, Empty), _method, _scope);
        _validator.Validate(new StructuredLoop(At(1), true, Empty, Some, Some), _method, _scope);
        _validator.Validate(new StructuredPostTestLoop(Empty, At(1), true, Empty, Empty), _method, _scope);
        _validator.Validate(new StructuredLoop(null, true, Some, Empty, Empty), _method, _scope);

        Assert.Equal(3, _occurrences.Asked);
        Rejects(new StructuredIf(At(0), Empty, Empty));
        Rejects(new StructuredLoop(At(0), true, Empty, Empty, Empty));
        Rejects(new StructuredPostTestLoop(Empty, At(0), true, Empty, Empty));
    }

    [Fact]
    public void AnUnconditionalLoopHasNeitherContinuationNorExit()
    {
        Rejects(new StructuredLoop(null, true, Empty, Some, Empty));
        Rejects(new StructuredLoop(null, true, Empty, Empty, Some));
    }

    [Fact]
    public void ALabelNamesABlockOrACopyOfOne()
    {
        _validator.Validate(new StructuredLabeledBlock(Id(0), Empty), _method, _scope);
        _validator.Validate(new StructuredLabeledBlock(Id(9), Empty) { Origin = Id(0) }, _method, _scope);

        Rejects(new StructuredLabeledBlock(Id(9), Empty));
        Rejects(new StructuredLabeledBlock(Id(1), Empty) { Origin = Id(0) });
        Rejects(new StructuredLabeledBlock(Id(9), Empty) { Origin = Id(8) });
    }

    [Fact]
    public void ALabeledLoopEndsInATransfer()
    {
        var loop = new StructuredLabeledLoop(Id(0), Some);

        _validator.Validate(loop, _method, _scope);

        Assert.Equal([loop.Body], _transfers.Asked);
        Rejects(new StructuredLabeledLoop(Id(9), Some));
    }

    [Fact]
    public void ADispatchersTransitionsStayInItOrLeaveByItsExits()
    {
        var dispatcher = new StructuredDispatcher(
            Id(0), [new(At(0), Id(0), Id(1)), new(At(1), null, null)], [new(Id(1), Empty)]);
        _validator.Validate(new StructuredDispatcher(null, [], []), _method, _scope);
        _validator.Validate(dispatcher with { Blocks = [new(At(0), Id(0), Id(1))] }, _method, _scope);

        // One that starts at a protected block starts at an exit, whose body holds it.
        _validator.Validate(
            dispatcher with { EntryBlock = Id(1), Blocks = [new(At(0), Id(0), Id(1))] }, _method, _scope);

        Rejects(dispatcher with { EntryBlock = Id(9) });
        Rejects(dispatcher with { Blocks = [new(At(0), Id(9), null)] });
        Rejects(dispatcher with { Blocks = [new(At(0), null, Id(9))] });
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("occurrences",
            Assert.Throws<ArgumentNullException>(() => new StructuredRegionValidator(null!, _transfers)).ParamName);
        Assert.Equal("transfers",
            Assert.Throws<ArgumentNullException>(() => new StructuredRegionValidator(_occurrences, null!)).ParamName);
    }

    private void Rejects(StructuredRegion region) =>
        Assert.Throws<InvalidOperationException>(() => _validator.Validate(region, _method, _scope));

    private sealed class Occurrences : IStructuredOccurrenceValidator
    {
        public int Asked { get; private set; }

        public void Validate(StructuredBlockOccurrence occurrence, StructuredMethod method,
            StructuredExceptionGroupId? activeGroup, bool allowConditional) => Asked++;
    }

    private sealed class Transfers : IStructuredTransferEndValidator
    {
        public List<StructuredSequence> Asked { get; } = [];

        public void Validate(StructuredSequence sequence, StructuredMethod method) => Asked.Add(sequence);
    }
}
