// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.Targets.TargetFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

public sealed class StructuredOccurrenceValidatorTests
{
    private static readonly StructuredExceptionGroupId Active = new(0);

    private readonly StructuredOccurrenceValidator _validator = new();
    private readonly StructuredMethod _method = Method(Return, Condition(0, 0), Leave(0)).With(
        Group(0, null, Continuation(1, 0), Continuation(2, 1)));

    [Theory]
    [InlineData(0, false, null)]
    [InlineData(1, true, null)]
    [InlineData(2, false, 1)]
    public void AcceptsABlockWhereItStands(int block, bool allowConditional, int? continuation) =>
        _validator.Validate(At(block, continuation: continuation), _method, Active, allowConditional);

    [Fact]
    public void ARoutingReplicaOfALeaveCarriesNoContinuation()
    {
        _validator.Validate(At(2, StructuredBlockRole.RoutingReplica), _method, null, false);
        Assert.Throws<InvalidOperationException>(() =>
            _validator.Validate(At(2, StructuredBlockRole.RoutingReplica, 1), _method, Active, false));
    }

    [Theory]
    [InlineData(1, false, null, true)]
    [InlineData(0, false, 1, true)]
    [InlineData(2, false, null, true)]
    [InlineData(2, false, 1, false)]
    [InlineData(2, false, 7, true)]
    [InlineData(2, false, 2, true)]
    [InlineData(9, false, null, true)]
    public void RejectsABlockThatCannotStandThere(int block, bool allowConditional, int? continuation, bool inGroup) =>
        Assert.Throws<InvalidOperationException>(() => _validator.Validate(
            At(block, continuation: continuation), _method, inGroup ? Active : null, allowConditional));
}
