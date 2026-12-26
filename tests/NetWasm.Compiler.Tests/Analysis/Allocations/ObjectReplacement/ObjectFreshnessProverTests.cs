// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

// The prover with its own steps, over whole bodies.
public sealed class ObjectFreshnessProverTests
{
    private static ObjectFreshnessProver Prover()
    {
        var merger = new ObjectFreshnessMerger();
        return new(new BlockFreshnessReader(merger), new ObjectFreshnessTransfer(new HandlerFreshnessRecorder(merger)), merger);
    }

    // Every newobj is an allocation, and every load of locals 0 and 1 a use.
    private static bool Proves(CilBuilder code, params CilExceptionRegion[] regions)
    {
        var body = Body(code, regions);
        var at = Enumerable.Range(0, body.Instructions.Length).ToArray();
        return Prover().Proves(
            Facts(body),
            [.. at.Where(index => body.Instructions[index].Operation == CilOperation.NewObject)
                .Select(index => Allocation(index, ((CilOperand.Index)body.Instructions[index + 1].Operand).Value))],
            new HashSet<int> { 0, 1 },
            [.. at.Where(index => body.Instructions[index].Operation == CilOperation.LoadLocal)
                .Select(static index => new ObjectUse(index, index + 1, ObjectUseKind.Drop, null))]);
    }

    private static CilBuilder Drop(CilBuilder code, int local) => code.Load(local).Op(CilOperation.Pop);

    [Fact]
    public void ALoadOfTheNewestObjectIsFresh()
    {
        Assert.True(Proves(Drop(Drop(new CilBuilder().New(0), 0).New(1), 1).Return()));
        Assert.True(Proves(Drop(new CilBuilder().New(0).Copy(0, 1), 1).Return()));
        Assert.False(Proves(Drop(new CilBuilder().New(0).New(1), 0).Return()));
        // Not yet allocated: null.
        Assert.False(Proves(Drop(new CilBuilder(), 0).Return()));
    }

    [Fact]
    public void PathsThatDisagreeLeaveALocalStale()
    {
        CilBuilder Diamond(int other) => Drop(new CilBuilder().New(0).Op(CilOperation.LoadInt32, 1)
            .Branch(CilOperation.BranchIfTrue, "join").New(other).Label("join"), 0).Return();

        // One path holds the first allocation's object, the other the second's.
        Assert.False(Proves(Diamond(0)));
        Assert.False(Proves(Diamond(1)));
    }

    // The state the loop's end brings back is what makes its start stale, a walk later.
    [Fact]
    public void ALoopsLaterRoundsAreFollowed()
    {
        CilBuilder Loop(Func<CilBuilder, CilBuilder> round) => round(new CilBuilder().New(0).Label("loop"))
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "loop").Return();

        Assert.True(Proves(Loop(static code => Drop(code, 0))));
        Assert.True(Proves(Loop(static code => Drop(code.New(1), 1))));
        Assert.False(Proves(Loop(static code => Drop(code, 0).New(1))));
    }

    // try { new 1; } catch { use 0; }: the handler may start after the newer object is made.
    [Fact]
    public void AHandlerSeesEveryPointOfItsRegion()
    {
        CilBuilder Code(Func<CilBuilder, CilBuilder> guarded) => Drop(guarded(new CilBuilder().New(0)).Branch(CilOperation.Leave, "end")
            .Op(CilOperation.Pop), 0).Branch(CilOperation.Leave, "end").Label("end").Return();

        Assert.False(Proves(Code(static code => code.New(1)), new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 3, 5, 4, PairKey, null)));
        Assert.True(Proves(Code(static code => code.Op(CilOperation.Nop)), new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 2, 4, 4, PairKey, null)));
    }

    // A block nothing reaches loads nothing.
    [Fact]
    public void AnUnreachedBlockIsNotRead() =>
        Assert.True(Proves(Drop(new CilBuilder().Branch(CilOperation.Branch, "end"), 0).Label("end").Return()));

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Prover().Proves(null!, [], new HashSet<int>(), []));
        Assert.Throws<ArgumentNullException>(() => Prover().Proves(Facts(Body(new CilBuilder().Return())), [], null!, []));
    }
}
