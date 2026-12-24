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

public sealed class StateTestReaderTests
{
    private static readonly StateSet States = new([4]);

    private readonly FakeDecider _comparisons = new();

    private StateTest? Test(MoveNextRewrite? rewrite, params (CilOperation, CilOperand)[] test)
    {
        var body = Read(test);
        return new StateTestReader(_comparisons, new KeptInstructionDecider()).Read(body, 1, rewrite ?? new MoveNextRewrite(body.Length), States, 3);
    }

    [Fact]
    public void APopTakesNoBranch()
    {
        Assert.Equal(new StateTest(StateTestOutcome.Never, 2), Test(null, (CilOperation.Pop, None)));
        Assert.Empty(_comparisons.Asked);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfFalse, CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfTrue, CilOperation.BranchIfNotEqual)]
    public void ATruthTestComparesTheStateWithZero(CilOperation test, CilOperation comparison)
    {
        Assert.Equal(new StateTest(StateTestOutcome.Either, 2), Test(null, (test, To(5))));
        Assert.Equal([(comparison, To(5), 3, 0)], _comparisons.Asked);
    }

    [Fact]
    public void AComparisonWithAConstantIsTheDeciders()
    {
        Assert.Equal(new StateTest(StateTestOutcome.Either, 3),
            Test(null, (CilOperation.LoadInt32, Constant(9)), (CilOperation.BranchIfLessThanSigned, To(5))));
        Assert.Equal([(CilOperation.BranchIfLessThanSigned, To(5), 3, 9)], _comparisons.Asked);

        _comparisons.Outcome = null;
        Assert.Null(Test(null, (CilOperation.LoadInt32, Constant(9)), (CilOperation.Add, None)));
    }

    // `ldc.i4 k; pop; pop`: with one pop only, or the second gone, it is no such test.
    [Fact]
    public void AnEmptiedTestTakesNoBranch()
    {
        Assert.Equal(new StateTest(StateTestOutcome.Never, 4),
            Test(null, (CilOperation.LoadInt32, Constant(9)), (CilOperation.Pop, None), (CilOperation.Pop, None)));
        Assert.Empty(_comparisons.Asked);

        _comparisons.Outcome = null;
        Assert.Null(Test(null, (CilOperation.LoadInt32, Constant(9)), (CilOperation.Pop, None)));
        var rewrite = new MoveNextRewrite(8);
        rewrite.Removed[3] = true;
        Assert.Null(Test(rewrite, (CilOperation.LoadInt32, Constant(9)), (CilOperation.Pop, None), (CilOperation.Pop, None)));
    }

    [Fact]
    public void AnythingElseIsNoTest()
    {
        Assert.Null(Test(null, (CilOperation.Add, None)));
        Assert.Null(Test(null, (CilOperation.LoadInt32, None)));
        var rewrite = new MoveNextRewrite(7);
        rewrite.Removed[2] = true;
        Assert.Null(Test(rewrite, (CilOperation.LoadInt32, Constant(9)), (CilOperation.BranchIfEqual, To(5))));
        Assert.Empty(_comparisons.Asked);
        Assert.Throws<ArgumentNullException>("rewrite", () => new StateTestReader(_comparisons, new KeptInstructionDecider()).Read([], 0, null!, States, 0));
    }

    private sealed class FakeDecider : IStateComparisonDecider
    {
        public StateTestOutcome? Outcome { get; set; } = StateTestOutcome.Either;

        public List<(CilOperation, CilOperand, int Start, int Constant)> Asked { get; } = [];

        public StateTestOutcome? Decide(CilOperation operation, CilOperand target, StateSet states, int start, int constant)
        {
            Assert.Same(States, states);
            Asked.Add((operation, target, start, constant));
            return Outcome;
        }
    }
}
