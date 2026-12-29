// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class TestedLoadRewriterTests
{
    private static CilMethodBody Rewrite(CilMethodBody body) => new TestedLoadRewriter(new BranchEntryCounter()).Rewrite(body);

    // held?.Dispose(), once the dup loads again.
    private static CilBuilder Disposing(CilBuilder code, CilOperation load = CilOperation.LoadLocal, string use = "use") =>
        code.Local(load, 1).Local(load, 1).Branch(CilOperation.BranchIfTrue, use).Op(CilOperation.Pop).Branch(CilOperation.Branch, "end")
            .Label("use").Op(CilOperation.Pop).Label("end").Return();

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void WhatIsTestedIsLoadedAgainWhereItIsUsed(CilOperation load) =>
        Assert.Equal($"{load}:1 BranchIfTrue->3 Branch->5 {load}:1 Pop Return", Show(Rewrite(Body(Disposing(new CilBuilder(), load)))));

    // Nops lie between, as code rewritten earlier leaves them.
    [Fact]
    public void WhatDoesNothingIsPassedOver() =>
        Assert.Equal("Nop LoadLocal:1 Nop BranchIfTrue->6 Nop Return LoadLocal:1 Pop Return", Show(Rewrite(Body(new CilBuilder().Load(1).Op(CilOperation.Nop).Load(1)
            .Op(CilOperation.Nop).Branch(CilOperation.BranchIfTrue, "use").Op(CilOperation.Nop).Op(CilOperation.Pop).Return()
            .Label("use").Op(CilOperation.Pop).Return()))));

    // held?.Use(other ?? throw ...): where the first object is used, the second is tested.
    [Fact]
    public void AUseMayBeginWithTheNextTest() =>
        Assert.Equal("LoadLocal:1 BranchIfTrue->3 Return LoadLocal:1 LoadLocal:0 BranchIfTrue->8 Pop Return LoadLocal:0 Pop Pop Return", Show(Rewrite(Body(new CilBuilder()
            .Load(1).Load(1).Branch(CilOperation.BranchIfTrue, "use").Op(CilOperation.Pop).Return()
            .Label("use").Load(0).Load(0).Branch(CilOperation.BranchIfTrue, "both").Op(CilOperation.Pop).Op(CilOperation.Pop).Return()
            .Label("both").Op(CilOperation.Pop).Op(CilOperation.Pop).Return()))));

    [Theory]
    [InlineData("another local")]
    [InlineData("a local and an argument")]
    [InlineData("the other test")]
    [InlineData("not dropped")]
    [InlineData("entered at the second load")]
    [InlineData("entered at the test")]
    [InlineData("the use has another way")]
    [InlineData("the use is run into")]
    public void AnyOtherLoadStays(string why)
    {
        var code = new CilBuilder();
        var body = Body(why switch
        {
            "another local" => code.Load(0).Load(1).Branch(CilOperation.BranchIfTrue, "use").Op(CilOperation.Pop).Return().Label("use").Op(CilOperation.Pop).Return(),
            "a local and an argument" => code.Load(1).Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "use").Op(CilOperation.Pop).Return()
                .Label("use").Op(CilOperation.Pop).Return(),
            "the other test" => code.Load(1).Load(1).Branch(CilOperation.BranchIfFalse, "use").Op(CilOperation.Pop).Return().Label("use").Op(CilOperation.Pop).Return(),
            "not dropped" => code.Load(1).Load(1).Branch(CilOperation.BranchIfTrue, "use").Local(CilOperation.StoreLocal, 0).Return().Label("use").Op(CilOperation.Pop).Return(),
            "entered at the second load" => code.Load(0).Branch(CilOperation.Branch, "again").Load(1).Label("again").Load(1).Branch(CilOperation.BranchIfTrue, "use")
                .Op(CilOperation.Pop).Return().Label("use").Op(CilOperation.Pop).Return(),
            "entered at the test" => code.Load(0).Load(0).Branch(CilOperation.Branch, "test").Load(1).Load(1).Label("test").Branch(CilOperation.BranchIfTrue, "use")
                .Op(CilOperation.Pop).Return().Label("use").Op(CilOperation.Pop).Return(),
            "the use has another way" => Disposing(code.Load(0).Load(0).Branch(CilOperation.BranchIfTrue, "use").Op(CilOperation.Pop)),
            _ => code.Load(1).Load(1).Branch(CilOperation.BranchIfTrue, "use").Op(CilOperation.Pop).Load(0).Label("use").Op(CilOperation.Pop).Return(),
        });

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new TestedLoadRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
