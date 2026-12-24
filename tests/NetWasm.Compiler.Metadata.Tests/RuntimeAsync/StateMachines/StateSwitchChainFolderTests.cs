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

public sealed class StateSwitchChainFolderTests
{
    private static (StateFold Fold, MoveNextRewrite Rewrite) Fold(ImmutableArray<CilInstruction> body, int start, params int[] states)
    {
        var rewrite = new MoveNextRewrite(body.Length);
        return (new StateSwitchChainFolder(new InstructionDropper(), new KeptInstructionDecider()).Fold(body, 0, 1, rewrite, new StateSet(states), start), rewrite);
    }

    // Less 3, state 4 is 1; the first case that names it is the one taken.
    [Fact]
    public void OneStatesChainBecomesABranchToItsCase()
    {
        var (fold, rewrite) = Fold(Read(Chain(1, (0, 17), (1, 18), (1, 19))), 3, 4);

        Assert.Equal(StateFold.Folded, fold);
        Assert.Equal(To(18), Branched(rewrite));
        Assert.Equal(Enumerable.Range(0, 17), Marked(rewrite.Removed));
        Assert.Equal(Enumerable.Range(1, 16), Marked(rewrite.Blocked));
    }

    [Fact]
    public void AChainNoStateTakesGoes()
    {
        var (fold, rewrite) = Fold(Read(Chain(1, (0, 12), (1, 13))), 0, 5, 6);

        Assert.Equal(StateFold.Folded, fold);
        Assert.Null(Branched(rewrite));
        Assert.Equal(Enumerable.Range(0, 12), Marked(rewrite.Removed));
    }

    // States 0 and 2: the case for 1, and a second case for 0 that the first shadows, go.
    [Fact]
    public void SeveralStatesKeepTheCasesTheyTake()
    {
        var (fold, rewrite) = Fold(Read(Chain(1, (0, 22), (1, 22), (0, 23), (2, 23))), 0, 0, 2);

        Assert.Equal(StateFold.Kept, fold);
        Assert.Equal(Enumerable.Range(6, 10), Marked(rewrite.Removed));
        Assert.Empty(Marked(rewrite.Blocked));
        Assert.Empty(rewrite.Replaced);
    }

    // One of two states takes a case: the read tells them apart.
    [Fact]
    public void AChainOnlySomeStatesTakeStays() =>
        Assert.Equal(StateFold.Kept, Fold(Read(Chain(1, (0, 7))), 0, 0, 5).Fold);

    // Each way a chain can differ from the decoder's: no constant, another test, a test that does not branch to the next
    // link, no pop, no branch to the case, a link that ends the body, no link, and no pop at the end.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void AMalformedChainIsUnmatched(int malformation)
    {
        (CilOperation, CilOperand)[] link =
        [
            (CilOperation.Duplicate, None),
            malformation == 0 ? (CilOperation.LoadLocal, Slot(1)) : (CilOperation.LoadInt32, Constant(0)),
            malformation == 1 ? (CilOperation.BranchIfEqual, To(6)) : (CilOperation.BranchIfNotEqual, To(malformation == 2 ? 7 : 6)),
            malformation == 3 ? (CilOperation.Nop, None) : (CilOperation.Pop, None),
            malformation == 4 ? (CilOperation.Nop, None) : (CilOperation.Branch, To(8)),
        ];
        var body = malformation switch
        {
            5 => Code([(CilOperation.LoadLocal, Slot(0)), .. link]),
            6 => Code((CilOperation.LoadLocal, Slot(0)), (CilOperation.Duplicate, None), (CilOperation.Pop, None), (CilOperation.Return, None)),
            _ => Read([.. link, (malformation == 7 ? CilOperation.Add : CilOperation.Pop, None)]),
        };

        var (fold, rewrite) = Fold(body, 0, 0);

        Assert.Equal(StateFold.Unmatched, fold);
        Assert.Empty(Marked(rewrite.Removed));
    }

    // A chain whose final pop an earlier fold removed.
    [Fact]
    public void AChainWithoutItsPopIsUnmatched()
    {
        var body = Read(Chain(1, (0, 7)));
        var rewrite = new MoveNextRewrite(body.Length);
        rewrite.Removed[6] = true;

        Assert.Equal(StateFold.Unmatched, new StateSwitchChainFolder(new InstructionDropper(), new KeptInstructionDecider()).Fold(body, 0, 1, rewrite, new StateSet([0]), 0));
    }

    [Fact]
    public void ARewriteAndTheStatesAreRequired()
    {
        Assert.Throws<ArgumentNullException>("rewrite", () => new StateSwitchChainFolder(new InstructionDropper(), new KeptInstructionDecider()).Fold([], 0, 1, null!, new StateSet([0]), 0));
        Assert.Throws<ArgumentNullException>("states", () => new StateSwitchChainFolder(new InstructionDropper(), new KeptInstructionDecider()).Fold([], 0, 1, new MoveNextRewrite(0), null!, 0));
    }
}
