// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectLoadFinderTests
{
    [Fact]
    public void AnArgumentThatStaysWhatWasPassedIsLoaded()
    {
        var body = Body(new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreArgument, 1)
            .Local(CilOperation.LoadArgumentAddress, 2).Op(CilOperation.Pop).Local(CilOperation.LoadArgument, 2).Op(CilOperation.Pop)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Pop).Return());

        var found = new ArgumentLoadFinder().Find(body).ToArray();

        Assert.Equal([0, 8], found.Select(static loaded => loaded.Load));
        Assert.All(found, static loaded => Assert.Empty(loaded.Stores));
    }

    [Fact]
    public void ANewObjectsLocalIsLoaded()
    {
        var body = Body(new CilBuilder()
            .New(0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .New(2).Local(CilOperation.LoadLocalAddress, 2).Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Pop).Return());

        var loaded = Assert.Single(new NewObjectLoadFinder(new LocalUseReader(), new Constructions()).Find(body));

        Assert.Equal(2, loaded.Load);
        Assert.Equal([1], loaded.Stores);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("uses", () => new NewObjectLoadFinder(null!, new Constructions()));
        Assert.Throws<ArgumentNullException>("constructions", () => new NewObjectLoadFinder(new LocalUseReader(), null!));
        Assert.Throws<ArgumentNullException>("body", () => new NewObjectLoadFinder(new LocalUseReader(), new Constructions()).Find(null!));
        Assert.Throws<ArgumentNullException>("body", () => new ArgumentLoadFinder().Find(null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }
}
