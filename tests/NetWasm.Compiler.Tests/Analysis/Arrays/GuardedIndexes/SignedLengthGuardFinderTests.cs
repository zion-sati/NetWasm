// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Ranges;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

public sealed class SignedLengthGuardFinderTests
{
    private static readonly GuardedIndexFixture Code = new("ret");
    private static readonly ArrayIndexGuard Bound = new(4, new((true, 0), (true, 1), 3));

    private static IReadOnlyDictionary<int, ArrayIndexGuard> Find(int indexFromTop, params IntegerRange?[]? stack)
    {
        var branch = RangeFixture.At(7, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(0));
        return new SignedLengthGuardFinder(new Guards(new SignedLengthGuard(2, branch, indexFromTop, Bound)), new Ranges(stack)).Find(Code.Flow, []);
    }

    [Fact]
    public void AnIndexThatIsNotBelowZeroIsBounded()
    {
        Assert.Equal(new Dictionary<int, ArrayIndexGuard> { [2] = Bound }, Find(1, RangeFixture.R(0, 5), RangeFixture.R(-9, 9)));
        Assert.Equal(new Dictionary<int, ArrayIndexGuard> { [2] = Bound }, Find(0, RangeFixture.R(-9, 9), RangeFixture.R(0, 5)));
    }

    // One that may be, one without a range, and a branch the ranges say nothing of.
    [Fact]
    public void AnyOtherIndexIsNot()
    {
        Assert.Empty(Find(1, RangeFixture.R(-1, 5), RangeFixture.R(0, 9)));
        Assert.Empty(Find(1, null, RangeFixture.R(0, 9)));
        Assert.Empty(Find(1, null));
    }

    [Fact]
    public void WithoutGuardsNoRangesAreAskedFor() => Assert.Empty(new SignedLengthGuardFinder(new Guards(), new Unasked()).Find(Code.Flow, []));

    [Fact]
    public void NeedsItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardFinder(null!, new Unasked()));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardFinder(new Guards(), null!));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardFinder(new Guards(), new Unasked()).Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardFinder(new Guards(), new Unasked()).Find(Code.Flow, null!));
    }

    private sealed class Guards(params SignedLengthGuard[] guards) : ISignedLengthGuardReader
    {
        public ImmutableArray<SignedLengthGuard> Read(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached) => [.. guards];
    }

    // With no stack, no answer for the branch.
    private sealed class Ranges(IntegerRange?[]? stack) : IIntegerRangeAnalysis
    {
        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets) =>
            stack is null ? new Dictionary<int, ImmutableArray<IntegerRange?>>() : offsets.ToDictionary(static offset => offset, _ => stack.ToImmutableArray());
    }

    private sealed class Unasked : IIntegerRangeAnalysis
    {
        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets) =>
            throw new InvalidOperationException();
    }
}
