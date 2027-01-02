// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.ReusedLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.ReusedLocals;

using static ObjectReplacementFixtures;

public sealed class ObjectStoreFinderTests
{
    private readonly ObjectStoreFinder _finder = new(new NewObjects());

    private int[] Find(CilBuilder code)
    {
        var body = Body(code.Return());
        return [.. _finder.Find(body, new LocalUseReader().Read(body)).Order()];
    }

    [Fact]
    public void OnlyWhatIsStoredRightAfterItsConstructionIsNew() =>
        Assert.Equal([1], Find(new CilBuilder().New(0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1)));

    // The copies come before the object in the code, as in a loop, and a local copied to itself is met again.
    [Fact]
    public void AnObjectGoesToEveryCopy() =>
        Assert.Equal([1, 3, 5, 7], Find(new CilBuilder().Copy(1, 2).Copy(0, 1).Copy(1, 1).New(0)));

    [Fact]
    public void CopiesOfOtherValuesAreNot() => Assert.Empty(Find(new CilBuilder().Copy(0, 1).Copy(1, 0)));

    // A store that starts the method has its value from elsewhere.
    [Fact]
    public void AStoreWithNothingBeforeItIsNot()
    {
        var body = Body(new CilBuilder().Local(CilOperation.StoreLocal, 0).Return());

        Assert.Empty(_finder.Find(body, new LocalUseReader().Read(body)));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = Body(new CilBuilder().Return());

        Assert.Throws<ArgumentNullException>("constructions", () => new ObjectStoreFinder(null!));
        Assert.Throws<ArgumentNullException>("body", () => _finder.Find(null!, new LocalUseReader().Read(body)));
        Assert.Throws<ArgumentNullException>("uses", () => _finder.Find(body, null!));
    }
}
