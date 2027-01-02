// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NamedLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SlotSharingFixtures;

namespace NetWasm.Compiler.Tests.Analysis.NamedLocals;

// A body with many locals loses those it doesn't name; one with few, or with a proof that names locals, stays as it is.
public sealed class UnusedLocalDropperTests
{
    private static readonly UnusedLocalDropper Dropper = new(new NamedLocalFinder(), new LocalRenumberer());

    [Fact]
    public void ManyLocalsLoseTheUnusedOnes()
    {
        var body = Naming(UnusedLocalDropper.ManyLocals + 1, 4, UnusedLocalDropper.ManyLocals);

        var dropped = Dropper.Drop(body);

        Assert.Equal(2, dropped.Locals.Length);
        Assert.Equal([0, 1], dropped.Instructions.Where(IsLocal).Select(Local));
        Assert.Same(dropped, Dropper.Drop(dropped));
    }

    [Fact]
    public void FewLocalsAreNotLookedAt()
    {
        var body = Naming(UnusedLocalDropper.ManyLocals, 4, 5);

        Assert.Same(body, new UnusedLocalDropper(new UnusedFinder(), new LocalRenumberer()).Drop(body));
    }

    [Fact]
    public void ABodyThatNamesEveryLocalStaysAsItIs()
    {
        var count = UnusedLocalDropper.ManyLocals + 1;
        var body = Naming(count, [.. Enumerable.Range(0, count)]);

        Assert.Same(body, Dropper.Drop(body));
    }

    [Fact]
    public void ABodyWithAProofKeepsItsNumbers()
    {
        var body = Naming(UnusedLocalDropper.ManyLocals + 1, 4, 5);
        var bounds = body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) };
        var checks = body with { IntegerCheckProof = new(body.Instructions, [], []) };

        Assert.Same(bounds, Dropper.Drop(bounds));
        Assert.Same(checks, Dropper.Drop(checks));
    }

    [Fact]
    public void AMissingBodyIsRefused() => Assert.Throws<ArgumentNullException>(() => Dropper.Drop(null!));

    [Fact]
    public void BothActorsAreNeeded()
    {
        Assert.Throws<ArgumentNullException>("named", () => new UnusedLocalDropper(null!, new LocalRenumberer()));
        Assert.Throws<ArgumentNullException>("renumberer", () => new UnusedLocalDropper(new NamedLocalFinder(), null!));
    }

    private static CilMethodBody Naming(int count, params int[] named)
    {
        var code = new CilBuilder();
        foreach (var local in named) code.Local(CilOperation.LoadLocal, local).Op(CilOperation.Pop);
        return Body([.. Enumerable.Repeat(IntType, count)], code.Return().Build());
    }

    private sealed class UnusedFinder : INamedLocalFinder
    {
        public LocalSlots Find(CilMethodBody body) => throw new InvalidOperationException("The limit is far.");
    }
}
