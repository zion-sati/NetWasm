// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.FlagVersioning;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FlagVersioning;

using static Constants.NonNullTestSupport;

public sealed class FlagLoopVersionerTests
{
    private static FlagLocalFinder Flags() => new(new NonFallthroughEntryFinder(), new LocalUseReader());

    private static FlagLoopVersioner Versioner(int budget = 100) => new(Flags(), Loops(), budget);

    private static VersionedLoopFinder Loops() => new(new JumpEnteredLoopFinder());

    private static (CilOperation, CilOperand?) StoreArg(int index) => (CilOperation.StoreArgument, new CilOperand.Index(index));

    // Local 0 and local 1 are ints.
    private static CilMethodBody Code(params (CilOperation, CilOperand?)[] code) => With([], code);

    private static CilMethodBody With(CilExceptionRegion[] regions, (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Int32]), code, locals: [Int32, Int32]).Body with { ExceptionRegions = [.. regions] };

    // flag = argument != 0; while (argument) { if (flag) ...; }
    private static (CilOperation, CilOperand?)[] Loop(params (CilOperation, CilOperand?)[] inside) =>
    [
        Int(0), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfFalse, 6), Int(1), StoreLocal(0),
        Branch(CilOperation.Branch, 7 + inside.Length), .. inside, Arg(0), Branch(CilOperation.BranchIfTrue, 7), Ret(),
    ];

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.ConstantI4 { Value: var value } => $"{value}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}->{target}",
        _ => $"{instruction.Operation}",
    }));

    // The copy is from 9 to 13, and the loop as it was from 16.
    [Fact]
    public void TheCopyRunsWhereTheFlagIsSet() =>
        Assert.Equal(
            "0 StoreLocal:0 LoadArgument:0 BranchIfFalse->6 1 StoreLocal:0 " +
            "LoadLocal:0 BranchIfFalse->15 Branch->12 1 BranchIfFalse->12 Nop LoadArgument:0 BranchIfTrue->9 Branch->21 " +
            "Branch->19 LoadLocal:0 BranchIfFalse->19 Nop LoadArgument:0 BranchIfTrue->16 Return",
            Show(Versioner().Rewrite(Code(Loop(LoadLocal(0), Branch(CilOperation.BranchIfFalse, 10), (CilOperation.Nop, null))))));

    // A loop that ends with an unconditional branch runs into nothing, and both flags are asked.
    [Fact]
    public void EveryFlagIsAskedOnce()
    {
        var body = Code(Int(1), StoreLocal(0), Int(0), StoreLocal(1), Branch(CilOperation.Branch, 7),
            LoadLocal(0), StoreArg(0), LoadLocal(1), Branch(CilOperation.BranchIfTrue, 10), Branch(CilOperation.Branch, 5), Ret());

        Assert.Equal(
            "1 StoreLocal:0 0 StoreLocal:1 LoadLocal:0 BranchIfFalse->14 LoadLocal:1 BranchIfFalse->14 Branch->11 1 StoreArgument:0 1 BranchIfTrue->20 Branch->9 " +
            "Branch->17 LoadLocal:0 StoreArgument:0 LoadLocal:1 BranchIfTrue->20 Branch->15 Return",
            Show(Versioner().Rewrite(body)));
    }

    // while (argument) { if (flag) ...; } with the condition ahead, as a protected block starts: the loop's own way back asks
    // too. The copy is from 5 to 9, and the loop as it was from 10.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoopEnteredAtItsConditionIsCopiedAheadOfIt(bool isProtected)
    {
        var body = With(isProtected ? [new(CilExceptionRegionKind.Finally, 2, 5, 7, 1, null, null)] : [],
            [Int(1), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfFalse, 7), LoadLocal(0), Pop(), Branch(CilOperation.Branch, 2), Ret()]);

        var rewritten = Versioner().Rewrite(body);

        Assert.Equal(
            "1 StoreLocal:0 LoadLocal:0 BranchIfFalse->10 Branch->5 LoadArgument:0 BranchIfFalse->15 1 Pop Branch->5 " +
            "LoadArgument:0 BranchIfFalse->15 LoadLocal:0 Pop Branch->2 Return",
            Show(rewritten));
        Assert.All(rewritten.ExceptionRegions, static region => Assert.Equal((2, 13), (region.TryOffset, region.TryLength)));
    }

    // Of the branches back to one head the last ends the loop, and one from outside into its middle rules it out.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void ALoopEnteredAtItsHeadHasNoOtherWayIn(bool entered, int loops)
    {
        var code = Code(Arg(0), Branch(CilOperation.BranchIfTrue, entered ? 4 : 2), Arg(0), Branch(CilOperation.BranchIfTrue, 2), Arg(0), Branch(CilOperation.BranchIfTrue, 2), Ret()).Instructions;

        var found = Loops().Find(code, Enumerable.Range(0, code.Length).ToDictionary(index => code[index].Offset), 100);

        Assert.Equal(loops, found.Count);
        Assert.All(found, static loop => Assert.Equal((2, 2, 5), (loop.Head, loop.Condition, loop.Back)));
        Assert.Empty(Loops().Find(code, Enumerable.Range(0, code.Length).ToDictionary(index => code[index].Offset), 3));
    }

    // A branch in the loop may skip a part of it. One from behind it into its middle rules it out, and is a loop itself.
    [Theory]
    [InlineData(8, 0, 5)]
    [InlineData(4, 4, 7)]
    public void ABranchFromBehindTheLoopIsAWayInAndOneInItIsNot(int target, int head, int back)
    {
        var code = Code(Arg(0), Branch(CilOperation.BranchIfFalse, 4), (CilOperation.Nop, null), (CilOperation.Nop, null), Arg(0), Branch(CilOperation.BranchIfTrue, 0),
            Arg(0), Branch(CilOperation.BranchIfTrue, target), Ret()).Instructions;

        var found = Assert.Single(Loops().Find(code, Enumerable.Range(0, code.Length).ToDictionary(index => code[index].Offset), 100));

        Assert.Equal((head, back), (found.Head, found.Back));
    }

    // Of two loops, one in the other, only the outer one is copied.
    [Fact]
    public void ALoopInTheCopiedOneIsNotCopiedOnItsOwn()
    {
        var rewritten = Versioner().Rewrite(Code(Loop(Branch(CilOperation.Branch, 10), LoadLocal(0), Pop(), Arg(0), Branch(CilOperation.BranchIfTrue, 8))));

        Assert.Single(rewritten.Instructions, static instruction => instruction is { Operation: CilOperation.LoadLocal } && instruction.Offset < 8);
        Assert.Equal(2, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadLocal));
    }

    [Theory]
    [InlineData("no flag")]
    [InlineData("not asked in the loop")]
    [InlineData("set in the loop")]
    [InlineData("too large")]
    [InlineData("holds a protected block")]
    public void AnyOtherLoopStays(string why)
    {
        var asks = Loop(LoadLocal(0), Pop());
        var body = why switch
        {
            "no flag" => Code([Arg(0), StoreLocal(0), .. Loop(LoadLocal(0), Pop())[2..6], Branch(CilOperation.Branch, 9), LoadLocal(0), Pop(), Arg(0), Branch(CilOperation.BranchIfTrue, 7), Ret()]),
            "not asked in the loop" => Code(Loop(Arg(0), Pop())),
            "set in the loop" => Code(Loop(LoadLocal(0), Pop(), Int(1), StoreLocal(0))),
            "holds a protected block" => With([new(CilExceptionRegionKind.Catch, 7, 1, 8, 1, null, null)], asks),
            _ => Code(asks),
        };

        Assert.Same(body, Versioner(why == "too large" ? 3 : 100).Rewrite(body));
    }

    [Fact]
    public void ALoopInAProtectedBlockIsCopiedInIt()
    {
        var body = With([new(CilExceptionRegionKind.Catch, 2, 9, 11, 1, null, null)], Loop(LoadLocal(0), Pop()));

        var region = Assert.Single(Versioner().Rewrite(body).ExceptionRegions);

        Assert.Equal((2, 17), (region.TryOffset, region.TryLength));
    }

    [Theory]
    [InlineData("stored from elsewhere")]
    [InlineData("another number")]
    [InlineData("its address is taken")]
    public void AnyOtherLocalIsNoFlag(string why)
    {
        var body = why switch
        {
            "stored from elsewhere" => Code(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 5), Pop(), Int(1), StoreLocal(0), Ret()),
            "another number" => Code(Int(1), StoreLocal(0), Int(2), StoreLocal(0), Ret()),
            _ => Code(Int(1), StoreLocal(0), (CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Pop(), Ret()),
        };

        Assert.DoesNotContain(0, Flags().Find(body).Select(static flag => flag.Local));
    }

    [Fact]
    public void FlagsComeInTheOrderOfTheirNumbers() =>
        Assert.Equal([0, 1], Flags().Find(Code(Int(1), StoreLocal(1), Int(0), StoreLocal(0), LoadLocal(1), Pop(), LoadLocal(0), Pop(), Ret())).Select(static flag => flag.Local));

    // Nor one that nothing is stored to.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALocalOfAnotherKindIsNoFlag(bool stored) =>
        Assert.Empty(Flags().Find(Body(Method(1, returns: Void, parameters: [Object]),
            [.. stored ? [Null(), StoreLocal(0)] : Array.Empty<(CilOperation, CilOperand?)>(), LoadLocal(0), Pop(), Ret()], locals: [Object]).Body));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new FlagLocalFinder(null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new FlagLocalFinder(new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Flags().Find(null!));
        Assert.Throws<ArgumentNullException>(() => new FlagLoopVersioner(null!, Loops(), 1));
        Assert.Throws<ArgumentNullException>(() => new FlagLoopVersioner(Flags(), null!, 1));
        Assert.Throws<ArgumentNullException>(() => Versioner().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new VersionedLoopFinder(null!));
        Assert.Throws<ArgumentNullException>(() => Loops().Find([], null!, 1));
    }
}
