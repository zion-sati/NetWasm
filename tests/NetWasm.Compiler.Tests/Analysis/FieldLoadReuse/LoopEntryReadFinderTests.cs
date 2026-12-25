// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class LoopEntryReadFinderTests
{
    private readonly LoopEntryReadFinder _finder = new(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()));

    // The loop's start and its first read, with every field read of the body asked for.
    private (int, int)[] Find(CilBuilder code, params CilExceptionRegion[] regions)
    {
        var body = Body(code) with { ExceptionRegions = [.. regions] };
        var reads = Enumerable.Range(0, body.Instructions.Length)
            .Where(index => body.Instructions[index].Operation is CilOperation.LoadField or CilOperation.LoadStaticField).ToArray();
        return [.. _finder.Find(body, reads).Select(static found => (found.Key, found.Value))];
    }

    private static CilBuilder Read(CilBuilder code) => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X));

    private static CilBuilder Again(CilBuilder code) => code.Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 0)
        .Branch(CilOperation.BranchIfTrue, "start").Return();

    [Fact]
    public void AReadBehindValuesALoopOnlyPushesComesFirst()
    {
        Assert.Equal([(1, 3)], Find(Again(Read(new CilBuilder().Op(CilOperation.Nop).Label("start").Op(CilOperation.Nop)))));
        Assert.Equal([(1, 10)], Find(Again(Read(new CilBuilder().Op(CilOperation.Nop).Label("start")
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Duplicate).Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt64, 1)
            .Op(CilOperation.LoadFloat32, 1).Op(CilOperation.LoadFloat64, 1).Op(CilOperation.LoadNull).Op(CilOperation.Nop)))));
        Assert.Equal([(1, 1)], Find(Again(new CilBuilder().Op(CilOperation.Nop).Label("start").Op(CilOperation.LoadStaticField, On(S)))));
    }

    [Fact]
    public void AnythingAheadOfTheReadThatMayBeSeenKeepsIt()
    {
        Assert.Empty(Find(Again(Read(new CilBuilder().Op(CilOperation.Nop).Label("start").Local(CilOperation.LoadLocal, 1)
            .Local(CilOperation.StoreLocal, 0)))));
        Assert.Empty(Find(Again(Read(new CilBuilder().Op(CilOperation.Nop).Label("start").Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadArrayLength).Op(CilOperation.Pop)))));
    }

    [Fact]
    public void TheMethodHasToRunOnIntoTheLoop()
    {
        // The method's first instruction, a loop jumped into, one after an unconditional jump, and a branch forward.
        Assert.Empty(Find(Again(Read(new CilBuilder().Label("start")))));
        Assert.Empty(Find(Again(Read(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "start")
            .Op(CilOperation.Nop).Label("start")))));
        Assert.Empty(Find(Again(Read(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "after").Return()
            .Label("start").Op(CilOperation.Nop).Label("after")))));
    }

    [Fact]
    public void ABlockThatStartsAtTheLoopOrBetweenItAndTheReadKeepsIt()
    {
        var code = Again(Read(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Label("start").Op(CilOperation.Nop)));

        // The loop starts at 2 and reads at 4.
        Assert.Equal([(2, 4)], Find(code));
        Assert.Equal([(2, 4)], Find(code, Try(1)));
        Assert.Empty(Find(code, Try(2)));
        Assert.Empty(Find(code, Try(3)));
    }

    [Fact]
    public void OnlyTheReadsAskedForCount()
    {
        var body = Body(Again(Read(new CilBuilder().Op(CilOperation.Nop).Label("start"))));

        Assert.Empty(_finder.Find(body, []));
        Assert.Empty(_finder.Find(body, [0]));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(body, null!));
    }

    // A try from the offset up to the loop's constant, and its catch after that.
    private static CilExceptionRegion Try(int start) => new(CilExceptionRegionKind.Catch, start, 6 - start, 8, 1, null, null);
}
