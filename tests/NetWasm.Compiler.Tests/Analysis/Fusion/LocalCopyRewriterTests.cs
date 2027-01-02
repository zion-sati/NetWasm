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

public sealed class LocalCopyRewriterTests
{
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly StackValueConsumerFinder Consumers =
        new(new StackValueTakerFinder(new StackEffectResolver(new OperandMethodResolver())));

    private static CilMethodBody Rewrite(CilMethodBody body) => new LocalCopyRewriter(Entries, Consumers, new LocalUseReader()).Rewrite(body);

    // x under `x.First = 1`, then y = x.
    private static CilBuilder Under(Func<CilBuilder, CilBuilder>? between = null)
    {
        var code = new CilBuilder().Load(0).Load(0).Op(CilOperation.LoadInt32, 1).Access(CilOperation.StoreField, First);
        return (between?.Invoke(code) ?? code).Local(CilOperation.StoreLocal, 1).Return();
    }

    [Fact]
    public void ALocalUnderOtherWorkIsLoadedRightBeforeItsStore() =>
        Assert.Equal("LoadLocal:0 LoadInt32 StoreField LoadLocal:0 StoreLocal:1 Return", Show(Rewrite(Body(Under()))));

    // Each value under the other goes to its own store.
    [Fact]
    public void EveryLoadLeftOnTheStackIsMoved() =>
        Assert.Equal("Nop LoadLocal:1 StoreLocal:2 LoadLocal:0 StoreLocal:1 Return", Show(Rewrite(Body(
            new CilBuilder().Load(0).Load(1).Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 1).Return()))));

    // A branch to the load that moved lands where it was.
    [Fact]
    public void ABranchToTheLoadStillRunsWhatFollowsIt() =>
        Assert.Equal("LoadLocal:0 LoadInt32 StoreField LoadLocal:0 StoreLocal:1 Branch->0", Show(Rewrite(Body(
            new CilBuilder().Label("start").Load(0).Load(0).Op(CilOperation.LoadInt32, 1).Access(CilOperation.StoreField, First)
                .Local(CilOperation.StoreLocal, 1).Branch(CilOperation.Branch, "start")))));

    public static TheoryData<string> Kept() => ["changed between", "address taken", "copied already", "taken by another", "left for the next block"];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLoadStays(string why)
    {
        var body = Body(why switch
        {
            "changed between" => Under(static code => code.Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0)),
            "address taken" => Under(static code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)),
            "copied already" => new CilBuilder().Copy(0, 1).Return(),
            "taken by another" => new CilBuilder().Load(0).Op(CilOperation.Nop).Op(CilOperation.Pop).Return(),
            _ => new CilBuilder().Load(0).Branch(CilOperation.Branch, "next").Label("next").Local(CilOperation.StoreLocal, 1).Return(),
        });

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new LocalCopyRewriter(null!, Consumers, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new LocalCopyRewriter(Entries, null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new LocalCopyRewriter(Entries, Consumers, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
