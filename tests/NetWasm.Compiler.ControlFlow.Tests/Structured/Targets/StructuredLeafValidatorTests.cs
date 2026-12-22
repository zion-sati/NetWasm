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

public sealed class StructuredLeafValidatorTests
{
    private readonly Occurrences _occurrences = new();
    private readonly StructuredLeafValidator _validator;
    private readonly StructuredMethod _method = Method(Return, Condition(0, 0)).With(Group(0, null, Continuation(1, 0)));

    public StructuredLeafValidatorTests() => _validator = new(_occurrences);

    [Fact]
    public void CodeStandsWhereItsBlockMay()
    {
        _validator.Validate(Code(0), _method, Scope(group: 0));

        Assert.Equal([(At(0), new StructuredExceptionGroupId(0), false)], _occurrences.Asked);
    }

    [Fact]
    public void LoopTransfersNeedALoop()
    {
        _validator.Validate(new StructuredLoopBreak(), _method, Scope(loops: 1));
        _validator.Validate(new StructuredLoopContinue(), _method, Scope(loops: 1));

        Rejects(new StructuredLoopBreak(), Scope());
        Rejects(new StructuredLoopContinue(), Scope());
    }

    [Fact]
    public void ADispatcherContinuationNeedsADispatcherAndABlock()
    {
        _validator.Validate(new StructuredDispatcherContinue(Id(0)), _method, Scope(dispatchers: 1));

        Rejects(new StructuredDispatcherContinue(Id(0)), Scope());
        Rejects(new StructuredDispatcherContinue(Id(9)), Scope(dispatchers: 1));
    }

    [Fact]
    public void AnExceptionRegionNamesAGroupAndItsContinuations()
    {
        _validator.Validate(new StructuredExceptionRegion(new(0), null), _method, Scope());
        _validator.Validate(new StructuredExceptionRegion(new(0), new StructuredContinuationId(1)), _method, Scope());
        _validator.Validate(Routed(1), _method, Scope(dispatchers: 1));

        Rejects(new StructuredExceptionRegion(new(9), null), Scope());
        Rejects(new StructuredExceptionRegion(new(0), new StructuredContinuationId(9)), Scope());
        Rejects(Routed(9), Scope(dispatchers: 1));
        Rejects(Routed(1), Scope());
    }

    [Fact]
    public void ASwitchBranchesToEnclosingLabels()
    {
        var table = new StructuredSwitch(At(1), [At(1, StructuredBlockRole.RoutingReplica)], [Id(0)], Id(1));

        _validator.Validate(table, _method, Scope(labels: [0, 1]));

        Assert.Equal(2, _occurrences.Asked.Count);
        Assert.All(_occurrences.Asked, asked => Assert.True(asked.AllowConditional));
        Rejects(table, Scope(labels: [0]));
        Rejects(table, Scope(labels: [1]));
        Rejects(table with { Head = At(0) }, Scope(labels: [0, 1]));
    }

    [Fact]
    public void ALabelBranchNeedsItsLabel()
    {
        _validator.Validate(new StructuredLabelBranch(Id(1)), _method, Scope(labels: [1]));

        Rejects(new StructuredLabelBranch(Id(1)), Scope());
    }

    [Fact]
    public void RejectsARegionItDoesNotKnow() => Rejects(StructuredSequence.Empty, Scope());

    [Fact]
    public void CollaboratorsAreRequired() =>
        Assert.Equal("occurrences", Assert.Throws<ArgumentNullException>(() => new StructuredLeafValidator(null!)).ParamName);

    private static StructuredExceptionRegion Routed(int continuation) =>
        new(new(0), null) { DispatcherContinuations = [new(continuation)] };

    private static StructuredValidationScope Scope(int? group = null, int loops = 0, int dispatchers = 0, int[]? labels = null) =>
        new(group is { } id ? new StructuredExceptionGroupId(id) : null, loops, dispatchers,
            [.. Array.ConvertAll(labels ?? [], Id)]);

    private void Rejects(StructuredRegion region, StructuredValidationScope scope) =>
        Assert.Throws<InvalidOperationException>(() => _validator.Validate(region, _method, scope));

    private sealed class Occurrences : IStructuredOccurrenceValidator
    {
        public List<(StructuredBlockOccurrence Occurrence, StructuredExceptionGroupId? Group, bool AllowConditional)> Asked { get; } = [];

        public void Validate(StructuredBlockOccurrence occurrence, StructuredMethod method,
            StructuredExceptionGroupId? activeGroup, bool allowConditional) =>
            Asked.Add((occurrence, activeGroup, allowConditional));
    }
}
