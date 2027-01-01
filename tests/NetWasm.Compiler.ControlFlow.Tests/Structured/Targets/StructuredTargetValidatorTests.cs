// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.Targets.TargetFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

public sealed class StructuredTargetValidatorTests
{
    private readonly Rules _rules = new();
    private readonly StructuredMethod _method = Method(Return, Return, Return);

    private static StructuredSequence Empty => StructuredSequence.Empty;

    [Fact]
    public void ChecksTheBlocksAndEachRegionWithWhatItSees()
    {
        var branch = new StructuredLabelBranch(Id(1));
        var body = Sequence(new StructuredLoop(At(0), true,
            Sequence(new StructuredLabeledBlock(Id(1), Sequence(branch))),
            Sequence(new StructuredLabeledLoop(Id(2), Sequence(Code(2)))),
            Sequence(Code(1))));

        Validate(_method with { Body = body });

        Assert.Equal(1, _rules.Tables);
        Assert.Equal((1, "1"), _rules.Seen(branch));
        Assert.Equal((1, "2"), _rules.Seen(Code(2)));
        Assert.Equal((0, ""), _rules.Seen(Code(1)));
        Assert.Equal(3, _rules.Entered.Count);
    }

    [Fact]
    public void ADispatchersExitsSeeItAndNameABlock()
    {
        var dispatcher = new StructuredDispatcher(null, [], [new(Id(0), Sequence(Code(1)))]);

        Validate(_method with { Body = Sequence(new StructuredPostTestLoop(Sequence(dispatcher), At(0), true, Empty, Empty)) });

        Assert.Equal(1, _rules.Dispatchers(Code(1)));
        Assert.Throws<InvalidOperationException>(() => Validate(_method with
        {
            Body = Sequence(dispatcher with { Exits = [new(Id(9), Empty)] }),
        }));
    }

    [Fact]
    public void AGroupsCodeIsWalkedOnceForEachFormOfTheRegionReachingIt()
    {
        var group = Group(0, null, Continuation(1, 0)) with
        {
            ProtectedParts = [new StructuredExceptionCode(Sequence(Code(0))), new StructuredNestedExceptionGroup(new(1))],
            Clauses =
            [
                Clause(CilExceptionRegionKind.Filter, Sequence(Code(1)), Sequence(Code(2))),
                Clause(CilExceptionRegionKind.Finally, Sequence(new StructuredLoopBreak())),
                Clause(CilExceptionRegionKind.Fault, Sequence(new StructuredLoopContinue())),
            ],
        };
        var region = new StructuredExceptionRegion(new(0), null);

        Validate((_method with { Body = Sequence(region, region) }).With(group, Group(1, 0)));

        Assert.Equal(1, _rules.Count(Code(0)));
        Assert.Equal(1, _rules.Count(Code(1)));
        Assert.Equal(1, _rules.Count(Code(2)));
        Assert.Equal(2, _rules.Count(region));
    }

    [Fact]
    public void ANestedPartNamesAGroup()
    {
        var group = Group(0, null) with { ProtectedParts = [new StructuredNestedExceptionGroup(new(9))] };

        Assert.Throws<InvalidOperationException>(() => Validate(
            (_method with { Body = Sequence(new StructuredExceptionRegion(new(0), null)) }).With(group)));
    }

    [Fact]
    public void AContinuationNoOtherPlaceTakesIsWalkedInTheParent()
    {
        var parent = Group(0, null, Continuation(1, 2));
        var group = Group(1, 0,
            Continuation(2, 0) with { Body = Sequence(Code(0)) },
            Continuation(3, 1) with { Body = Sequence(Code(1)) },
            Continuation(4, 2) with { Body = Sequence(Code(2)) });
        var region = new StructuredExceptionRegion(new(1), new StructuredContinuationId(2))
        {
            DispatcherContinuations = [new(3)],
        };

        Validate((_method with { Body = Sequence(region) }).With(parent, group));

        Assert.Equal(0, _rules.Count(Code(0)));
        Assert.Equal(0, _rules.Count(Code(1)));
        Assert.Equal(0, _rules.Count(Code(2)));

        Validate((_method with { Body = Sequence(region with { FallthroughContinuation = null }) }).With(parent, group));

        Assert.Equal(1, _rules.Count(Code(0)));
    }

    // A continuation's code stands among the code around its region; a group's own code does not.
    [Fact]
    public void AContinuationSeesTheLabelsAroundItsRegion()
    {
        var branch = new StructuredLabelBranch(Id(1));
        var group = Group(0, null, Continuation(1, 1) with { Body = Sequence(branch) }) with
        {
            ProtectedParts = [new StructuredExceptionCode(Sequence(Code(0)))],
        };

        Validate((_method with
        {
            Body = Sequence(new StructuredLabeledBlock(Id(1), Sequence(new StructuredExceptionRegion(new(0), null)))),
        }).With(group));

        Assert.Equal((0, "1"), _rules.Seen(branch));
        Assert.Equal((0, ""), _rules.Seen(Code(0)));
    }

    [Fact]
    public void AGroupsContinuationDispatcherStandsForItsContinuations()
    {
        var dispatcher = new StructuredDispatcher(null, [], []);
        var group = Group(0, null, Continuation(1, 0) with { Body = Sequence(Code(0)) }) with
        {
            ContinuationDispatcher = dispatcher,
        };

        Validate((_method with { Body = Sequence(new StructuredExceptionRegion(new(0), null)) }).With(group));

        Assert.Equal(0, _rules.Count(Code(0)));
        Assert.Contains(dispatcher, _rules.Entered);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("blocks", Missing(() => new StructuredTargetValidator(null!, _rules, _rules)));
        Assert.Equal("leaves", Missing(() => new StructuredTargetValidator(_rules, null!, _rules)));
        Assert.Equal("regions", Missing(() => new StructuredTargetValidator(_rules, _rules, null!)));
        Assert.Throws<ArgumentNullException>(() => Validate(null!));

        static string? Missing(Func<object> construct) => Assert.Throws<ArgumentNullException>(construct).ParamName;
    }

    private static StructuredExceptionClause Clause(
        CilExceptionRegionKind kind, StructuredSequence handler, StructuredSequence? filter = null) =>
        new(kind, 0, 1, null, null, handler, filter) { HandlerBlock = Id(0) };

    private void Validate(StructuredMethod method) =>
        new StructuredTargetValidator(_rules, _rules, _rules).Validate(method);

    private sealed class Rules : IStructuredBlockTableValidator, IStructuredLeafValidator, IStructuredRegionValidator
    {
        private readonly List<(StructuredRegion Region, StructuredValidationScope Scope)> _leaves = [];

        public int Tables { get; private set; }
        public List<StructuredRegion> Entered { get; } = [];

        public void Validate(StructuredMethod method) => Tables++;

        public int Count(StructuredRegion region) => _leaves.Count(leaf => leaf.Region.Equals(region));

        public (int Loops, string Labels) Seen(StructuredRegion region)
        {
            var scope = _leaves.Single(leaf => leaf.Region.Equals(region)).Scope;
            return (scope.LoopDepth, string.Join(",", scope.Labels.Select(label => label.Value).Order()));
        }

        public int Dispatchers(StructuredRegion region) =>
            _leaves.Single(leaf => leaf.Region.Equals(region)).Scope.DispatcherDepth;

        void IStructuredLeafValidator.Validate(StructuredRegion region, StructuredMethod method, StructuredValidationScope scope) =>
            _leaves.Add((region, scope));

        void IStructuredRegionValidator.Validate(StructuredRegion region, StructuredMethod method, StructuredValidationScope scope) =>
            Entered.Add(region);
    }
}
