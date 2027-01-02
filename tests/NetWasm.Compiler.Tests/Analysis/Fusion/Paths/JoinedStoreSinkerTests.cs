// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class JoinedStoreSinkerTests
{
    private static CilMethodBody Rewrite(CilMethodBody body) => new JoinedStoreSinker(new BranchEntryCounter()).Rewrite(body);

    private static CilBuilder Kept(CilBuilder code, int local) => code.Local(CilOperation.StoreLocal, local).Load(local);

    // local = test ? one : other, which goes on on the stack too.
    private static CilBuilder Chosen(CilBuilder code, int local = 0, int other = 0, string join = "join") =>
        Kept(Kept(code.Load(2).Branch(CilOperation.BranchIfFalse, "other").Load(1), local).Branch(CilOperation.Branch, join).Label("other").Load(2), other);

    [Fact]
    public void TheJoinStoresWhatEveryPathStoredLast() =>
        Assert.Equal("LoadLocal:2 BranchIfFalse->4 LoadLocal:1 Branch->5 LoadLocal:2 StoreLocal:0 LoadLocal:0 Pop Return",
            Show(Rewrite(Body(Chosen(new CilBuilder()).Label("join").Op(CilOperation.Pop).Return()))));

    // Each comes by a branch, one past code that does nothing, and none runs into the join.
    [Fact]
    public void PathsThatAllBranchToTheJoinShareItsStore() =>
        Assert.Equal("LoadLocal:2 BranchIfFalse->5 LoadLocal:1 Nop Branch->7 LoadLocal:2 Branch->7 StoreLocal:0 LoadLocal:0 Pop Return",
            Show(Rewrite(Body(Kept(Kept(new CilBuilder().Load(2).Branch(CilOperation.BranchIfFalse, "other").Load(1), 0).Op(CilOperation.Nop).Branch(CilOperation.Branch, "join")
                .Label("other").Load(2), 0).Branch(CilOperation.Branch, "join").Label("join").Op(CilOperation.Pop).Return()))));

    // The first join is a way to the second, so its store is what the second would move: one is moved, the other stays.
    [Fact]
    public void AStoreIsMovedOnce()
    {
        var code = Chosen(new CilBuilder(), join: "first").Label("first").Local(CilOperation.StoreLocal, 1).Load(1).Branch(CilOperation.Branch, "second");
        var body = Body(Kept(code.Label("third").Load(2), 1).Label("second").Op(CilOperation.Pop).Return());

        Assert.Equal("LoadLocal:2 BranchIfFalse->4 LoadLocal:1 Branch->5 LoadLocal:2 StoreLocal:0 LoadLocal:0 StoreLocal:1 LoadLocal:1 Branch->13 LoadLocal:2 StoreLocal:1 " +
            "LoadLocal:1 Pop Return", Show(Rewrite(body)));
    }

    [Theory]
    [InlineData("different locals")]
    [InlineData("stored and another loaded")]
    [InlineData("only loaded")]
    [InlineData("nothing before it")]
    [InlineData("a conditional way")]
    [InlineData("a conditional way and another")]
    [InlineData("one way")]
    [InlineData("the branch has another way")]
    [InlineData("the load has another way")]
    [InlineData("a nop between has another way")]
    public void AnyOtherJoinStays(string why)
    {
        var code = new CilBuilder();
        var body = Body((why switch
        {
            "different locals" => Chosen(code, 0, 1),
            "stored and another loaded" => Kept(code.Load(2).Branch(CilOperation.BranchIfFalse, "other").Load(1).Local(CilOperation.StoreLocal, 0).Load(1)
                .Branch(CilOperation.Branch, "join").Label("other").Load(2), 0),
            "only loaded" => code.Load(2).Branch(CilOperation.BranchIfFalse, "other").Op(CilOperation.Nop).Load(0).Branch(CilOperation.Branch, "join").Label("other").Load(0),
            "nothing before it" => code.Load(0).Branch(CilOperation.Branch, "join").Load(0),
            "a conditional way" => Kept(Kept(code.Load(1), 0).Load(2).Branch(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop).Load(1), 0),
            "a conditional way and another" => Kept(Kept(code.Load(2).Branch(CilOperation.BranchIfFalse, "other").Load(1), 0).Branch(CilOperation.Branch, "join")
                .Label("other").Load(1).Load(2).Branch(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop).Load(2), 0),
            "one way" => Kept(code.Load(1), 0).Branch(CilOperation.Branch, "join"),
            "the branch has another way" => Kept(Kept(code.Load(1).Load(2).Branch(CilOperation.BranchIfTrue, "on").Op(CilOperation.Pop).Load(1), 0).Label("on")
                .Branch(CilOperation.Branch, "join").Load(2), 0),
            "the load has another way" => Kept(code.Load(2).Branch(CilOperation.BranchIfTrue, "on").Load(1).Local(CilOperation.StoreLocal, 0).Label("on").Load(0)
                .Branch(CilOperation.Branch, "join").Load(2), 0),
            _ => Kept(Kept(code.Load(1).Load(2).Branch(CilOperation.BranchIfTrue, "on").Op(CilOperation.Pop).Load(1), 0).Label("on").Op(CilOperation.Nop)
                .Branch(CilOperation.Branch, "join").Load(2), 0),
        }).Label("join").Op(CilOperation.Pop).Return());

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new JoinedStoreSinker(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
