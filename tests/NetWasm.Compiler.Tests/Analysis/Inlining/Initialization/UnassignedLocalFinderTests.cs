// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Initialization;

// The callee's locals it may read before writing, by forward definite assignment; whether an address initializes its
// local whole is the decider's answer.
public sealed class UnassignedLocalFinderTests
{
    private readonly GivenInitializations _initializations = new();
    private readonly UnassignedLocalFinder _finder;

    public UnassignedLocalFinderTests() => _finder = new(_initializations);

    [Fact]
    public void AMethodWithoutLocalsInitOrLocalsNeedsNoZeroing()
    {
        CilInstruction[] reads = [I(0, CilOperation.LoadLocal, Local(0)), I(1, CilOperation.Return)];
        Assert.Empty(_finder.Find(Body([Integer], reads) with { InitializesLocals = false }));
        Assert.Empty(_finder.Find(Body([], [I(0, CilOperation.Return)])));
        Assert.Empty(_finder.Find(Body([Integer], [])));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
    }

    // A local stored before any read needs nothing; one read first does.
    [Fact]
    public void ALocalReadBeforeItsFirstStoreIsUnassigned()
    {
        var body = Body([Integer, Integer],
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.StoreLocal, Local(0)),
            I(2, CilOperation.LoadLocal, Local(0)),
            I(3, CilOperation.LoadLocal, Local(1)),
            I(4, CilOperation.Add),
            I(5, CilOperation.Return),
        ]);

        Assert.Equal([1], _finder.Find(body));
    }

    [Fact]
    public void APathMayRunToTheEndOfTheCode() => Assert.Equal([1], _finder.Find(Body([Integer, Integer],
    [
        I(0, CilOperation.LoadLocal, Local(1)), I(1, CilOperation.StoreLocal, Local(0)), I(2, CilOperation.Nop),
    ])));

    // Paths merge to what every one of them assigned: a store on one arm leaves the local unassigned after the join,
    // stores on both arms do not.
    [Theory]
    [InlineData(false, new[] { 0 })]
    [InlineData(true, new int[0])]
    public void PathsJoinToWhatEachAssigned(bool bothArms, int[] expected)
    {
        CilInstruction[] code = bothArms
            ?
            [
                I(0, CilOperation.LoadArgument, Local(0)),
                I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
                I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(3, CilOperation.StoreLocal, Local(0)),
                I(4, CilOperation.Branch, new CilOperand.BranchTarget(7)),
                I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                I(6, CilOperation.StoreLocal, Local(0)),
                I(7, CilOperation.LoadLocal, Local(0)),
                I(8, CilOperation.Return),
            ]
            :
            [
                I(0, CilOperation.LoadArgument, Local(0)),
                I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
                I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(3, CilOperation.StoreLocal, Local(0)),
                I(4, CilOperation.LoadLocal, Local(0)),
                I(5, CilOperation.Return),
            ];

        Assert.Equal(expected, _finder.Find(Body([Integer], code)));
    }

    // A loop whose body reads the local before storing it reads it unassigned on the first pass; the back edge merges
    // the stored state into the header, which narrows nothing further.
    [Fact]
    public void ALoopReadsItsLocalUnassignedOnTheFirstPass()
    {
        var body = Body([Integer],
        [
            I(0, CilOperation.LoadLocal, Local(0)),
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(2, CilOperation.Add),
            I(3, CilOperation.StoreLocal, Local(0)),
            I(4, CilOperation.LoadArgument, Local(0)),
            I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
            I(6, CilOperation.LoadLocal, Local(0)),
            I(7, CilOperation.Return),
        ]);

        Assert.Equal([0], _finder.Find(body));
    }

    // `0: ldc 1; 1: stloc 0; 2: ldc 1; 3: stloc 1; 4: leave 9; 5: pop; 6: ldloc 0; 7: ldloc 1; 8: leave 9; 9: ldloc 1; ret`,
    // whose try block starts at 0, 2 or 4: an exception may come before any store of the block, so the handler, and the
    // code after it, may read what the block stores.
    [Theory]
    [InlineData(0, false, new[] { 0, 1 })]
    [InlineData(2, false, new[] { 1 })]
    [InlineData(4, false, new int[0])]
    [InlineData(2, true, new[] { 1 })]
    public void AHandlerStartsWithWhatWasAssignedBeforeItsBlock(int tryOffset, bool filtered, int[] expected)
    {
        var body = Body([Integer, Integer],
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(1, CilOperation.StoreLocal, Local(0)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(3, CilOperation.StoreLocal, Local(1)),
            I(4, CilOperation.Leave, Target(9)),
            I(5, CilOperation.Pop), I(6, CilOperation.LoadLocal, Local(0)), I(7, CilOperation.LoadLocal, Local(1)),
            I(8, filtered ? CilOperation.EndFilter : CilOperation.Leave, filtered ? null : Target(9)),
            I(9, CilOperation.LoadLocal, Local(1)), I(10, CilOperation.Return),
        ]) with
        {
            ExceptionRegions =
            [
                filtered
                    ? new(CilExceptionRegionKind.Filter, tryOffset, 5 - tryOffset, 9, 2, null, 5)
                    : new(CilExceptionRegionKind.Catch, tryOffset, 5 - tryOffset, 5, 4, null, null),
            ],
        };

        Assert.Equal(expected, _finder.Find(body));
    }

    // Code that ends in no transfer, as a finally's does, ends the walk.
    [Fact]
    public void AWalkEndsWithTheCode()
    {
        var body = Body([Integer], [I(0, CilOperation.LoadLocal, Local(0)), I(1, CilOperation.Pop), I(2, CilOperation.EndFinally)]);

        Assert.Equal([0], _finder.Find(body));
    }

    // An address that initializes its local whole is a store, and one that does not may be read through.
    [Theory]
    [InlineData(true, new int[0])]
    [InlineData(false, new[] { 1 })]
    public void AnAddressIsAStoreWhenItInitializesTheLocalWhole(bool whole, int[] expected)
    {
        _initializations.Whole = whole;
        var body = Body([Integer, Point],
        [
            I(0, CilOperation.LoadLocalAddress, Local(1)), I(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Point)),
            I(2, CilOperation.LoadLocal, Local(1)), I(3, CilOperation.Return),
        ]);

        Assert.Equal(expected, _finder.Find(body));
        Assert.Equal([(0, 1)], _initializations.Asked);
    }

    private sealed class GivenInitializations : IWholeInitializationDecider
    {
        internal bool Whole { get; set; }

        internal HashSet<(int Position, int Local)> Asked { get; } = [];

        public bool InitializesWhole(CilMethodBody body, int position, int local)
        {
            Asked.Add((position, local));
            return Whole;
        }
    }
}
