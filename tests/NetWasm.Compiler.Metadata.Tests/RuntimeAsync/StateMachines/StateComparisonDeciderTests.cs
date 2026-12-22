// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class StateComparisonDeciderTests
{
    private static StateTestOutcome? Decide(CilOperation operation, int constant, int start, params int[] states) =>
        new StateComparisonDecider(new IntegerComparisonOperationDecider()).Decide(operation, To(6), new StateSet(states), start, constant);

    // States -1, 0 and 2: unsigned, -1 orders above both others.
    [Theory]
    [InlineData(CilOperation.BranchIfEqual, 7, false)]
    [InlineData(CilOperation.BranchIfEqual, 2, null)]
    [InlineData(CilOperation.BranchIfNotEqual, 7, true)]
    [InlineData(CilOperation.BranchIfNotEqual, 0, null)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 5, false)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 0, null)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, -1, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 3, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 0, null)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 0, null)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 0, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, -1, null)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, -1, true)]
    public void EveryStateDecidesTheComparison(CilOperation operation, int constant, bool? taken) =>
        Assert.Equal(taken switch
        {
            true => StateTestOutcome.Always(To(6)),
            false => StateTestOutcome.Never,
            null => StateTestOutcome.Either,
        }, Decide(operation, constant, 0, -1, 0, 2));

    [Theory]
    [InlineData(CilOperation.BranchIfEqual, true)]
    [InlineData(CilOperation.BranchIfNotEqual, false)]
    public void TheOneStateThatEqualsTheConstantAfterTheShiftIsEqual(CilOperation operation, bool taken) =>
        Assert.Equal(taken ? StateTestOutcome.Always(To(6)) : StateTestOutcome.Never, Decide(operation, 2, 3, 5));

    // Unsigned, the states from the shift up order below the ones under it.
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 2, 1, 1, 2, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 5, 1, 0, 2, null)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 3, 5, 0, 1, true)]
    public void AnUnsignedComparisonOrdersTheStatesFromTheShiftFirst(CilOperation operation, int constant, int start, int first,
        int second, bool? taken) =>
        Assert.Equal(taken is true ? StateTestOutcome.Always(To(6)) : StateTestOutcome.Either, Decide(operation, constant, start, first, second));

    [Theory]
    [InlineData(-10, int.MaxValue)]
    [InlineData(10, int.MinValue)]
    public void AShiftThatCouldWrapKeepsTheComparison(int start, int state) =>
        Assert.Equal(StateTestOutcome.Either, Decide(CilOperation.BranchIfGreaterThanSigned, 0, start, state));

    [Fact]
    public void WhatIsNoComparingBranchIsNotDecided()
    {
        Assert.Null(Decide(CilOperation.BranchIfTrue, 1, 0, 0));
        Assert.Null(new StateComparisonDecider(new IntegerComparisonOperationDecider())
            .Decide(CilOperation.CompareGreaterThanSigned, None, new StateSet([0]), 0, 1));
    }
}
