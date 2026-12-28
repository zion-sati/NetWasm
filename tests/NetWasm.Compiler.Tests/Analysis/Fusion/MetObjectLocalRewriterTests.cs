// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class MetObjectLocalRewriterTests
{
    private readonly Objects _objects = new();

    private CilMethodBody Rewrite(CilMethodBody body) => new MetObjectLocalRewriter(_objects).Rewrite(body);

    private static CilMethodBody Code() => Body(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "two").Load(0)
        .Branch(CilOperation.Branch, "join").Label("two").Load(1).Label("join").Op(CilOperation.Pop).Return());

    // The branch to the join lands on the load of the local both paths stored to, which is after the method's three.
    [Fact]
    public void EachPathStoresItsObjectToOneLocal()
    {
        _objects.Met.Add(new(5, Pair, [2, 4]));

        var body = Rewrite(Code());

        Assert.Equal("LoadInt32 BranchIfTrue->5 LoadLocal:0 StoreLocal:3 Branch->7 LoadLocal:1 StoreLocal:3 LoadLocal:3 Pop Return", Show(body));
        Assert.Equal([Pair, Pair, Pair, Pair], body.LocalSignatureTypes);
        Assert.Equal(Enumerable.Repeat(CliValueKind.ManagedReference, 4), body.Locals);
    }

    // The instructions added are at the line of the load, and of the code after the join.
    [Fact]
    public void TheNewInstructionsKeepTheLinesOfTheOnesTheyComeFrom()
    {
        _objects.Met.Add(new(5, Pair, [2, 4]));
        var code = Code();

        var body = Rewrite(code with { Instructions = [.. code.Instructions.Select(static instruction => instruction with { SequencePointOffset = 100 + instruction.Offset })] });

        Assert.Equal([100, 101, 102, 102, 103, 104, 104, 105, 105, 106], body.Instructions.Select(static instruction => instruction.LineOffset));
    }

    // The code after one join may load a local to bring its object to the next.
    [Fact]
    public void EachPlaceHasALocalOfItsOwn()
    {
        _objects.Met.Add(new(5, Pair, [2, 4]));
        _objects.Met.Add(new(6, Other, [5]));

        var body = Rewrite(Code());

        Assert.Equal("LoadInt32 BranchIfTrue->5 LoadLocal:0 StoreLocal:3 Branch->7 LoadLocal:1 StoreLocal:3 LoadLocal:3 Pop StoreLocal:4 LoadLocal:4 Return", Show(body));
        Assert.Equal([Pair, Pair, Pair, Pair, Other], body.LocalSignatureTypes);
    }

    [Fact]
    public void ABodyWhereNoneMeetIsUntouched()
    {
        var body = Code();

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new MetObjectLocalRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private sealed class Objects : IMetObjectFinder
    {
        public List<MetObject> Met { get; } = [];

        public ImmutableArray<MetObject> Find(CilMethodBody body) => [.. Met];
    }
}
