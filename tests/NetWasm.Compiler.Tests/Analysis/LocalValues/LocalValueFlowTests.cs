// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class LocalValueFlowTests
{
    private static ImmutableArray<LocalBlock> Find(CilMethodBody body)
    {
        IntegerCode.Validate(body);
        return Flow.Find(Methods.Read(body));
    }

    // What the block that starts with the labelled instruction is entered with.
    private static ImmutableArray<HeldValue> At(CilMethodBody body, IntegerCode code, string label) =>
        Assert.Single(Find(body), block => block.Code[0].Offset == code[label]).Held;

    [Fact]
    public void ADistanceTwoWaysShareIsKept()
    {
        var code = new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "other")
            .Ld(1).Store(0).Ld(2).Store(1).Ld(9).Store(2).Go(CilOperation.Branch, "both")
            .Label("other").Arg(1).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(1).Ld(9).Store(2)
            .Label("both").Load(0).Op(CilOperation.Return);

        var held = At(Ints(code), code, "both");

        Assert.Equal(1, Distance(held, 1, 0));
        Assert.Equal(new HeldValue(HeldValue.Constant, 9), held[2]);
        Assert.Null(Distance(held, 3, 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALoopKeepsADistanceThatEachRoundKeeps(bool both)
    {
        var code = new IntegerCode().Ld(0).Store(0).Ld(-1).Store(1)
            .Label("loop").Load(0).Ld(1).Op(CilOperation.Add).Store(0);
        if (both) code.Load(1).Ld(1).Op(CilOperation.Add).Store(1);
        code.Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "loop").Load(1).Op(CilOperation.Return);

        Assert.Equal(both ? 1 : null, Distance(At(Ints(code), code, "loop"), 0, 1));
    }

    // Each round's value is a new one, though one store gives it.
    [Fact]
    public void AStoresValueInOneRoundIsNotTheNexts()
    {
        var code = new IntegerCode().Arg(0).Store(0).Load(0).Store(1)
            .Label("loop").Load(0).Store(1).Arg(1).Store(0)
            .Label("test").Load(0).Load(1).Go(CilOperation.BranchIfLessThanSigned, "loop").Load(1).Op(CilOperation.Return);

        Assert.Null(Distance(At(Ints(code), code, "loop"), 0, 1));
    }

    [Fact]
    public void ABlockThatStoresAllAgainEndsTheSame()
    {
        var code = new IntegerCode().Ld(0).Store(0)
            .Label("loop").Ld(5).Store(0).Arg(0).Go(CilOperation.BranchIfTrue, "loop").Label("after").Load(0).Op(CilOperation.Return);

        var body = Ints(code);

        Assert.NotEqual(HeldValue.Constant, At(body, code, "loop")[0].Class);
        Assert.Equal(new HeldValue(HeldValue.Constant, 5), At(body, code, "after")[0]);
    }

    [Fact]
    public void LeavesOutNopsAndCodeControlNeverReaches()
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Ld(1).Op(CilOperation.Return).Label("never").Ld(2).Op(CilOperation.Return);

        var block = Assert.Single(Flow.Find(Methods.Read(Ints(code))));

        Assert.Equal([CilOperation.LoadInt32, CilOperation.Return], block.Code.Select(static instruction => instruction.Operation));
    }

    // The finally runs on the way from the leave to what follows.
    [Fact]
    public void ALocalAHandlerStoresIsUnknownInEachBlock()
    {
        var code = new IntegerCode().Ld(1).Store(0).Ld(2).Store(1).Go(CilOperation.Leave, "after")
            .Label("finally").Ld(7).Store(0).Op(CilOperation.EndFinally)
            .Label("after").Load(0).Load(1).Op(CilOperation.Add).Op(CilOperation.Return);
        var body = Ints(code, static code => [new(CilExceptionRegionKind.Finally, 0, code["finally"], code["finally"], code["after"] - code["finally"], null, null)]);

        Assert.NotEqual(HeldValue.Constant, At(body, code, "after")[0].Class);
        Assert.Equal(new HeldValue(HeldValue.Constant, 2), At(body, code, "after")[1]);
        Assert.All(At(body, code, "finally"), static held => Assert.NotEqual(HeldValue.Constant, held.Class));
    }

    [Fact]
    public void NothingIsKnownInAFilterOrItsHandler()
    {
        var code = new IntegerCode().Ld(1).Store(0)
            .Label("try").Ld(2).Store(1).Go(CilOperation.Leave, "after")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after")
            .Label("after").Load(0).Op(CilOperation.Return);
        var body = Ints(code, static code => [new(CilExceptionRegionKind.Filter, code["try"], code["filter"] - code["try"],
            code["handler"], code["after"] - code["handler"], null, code["filter"])]);

        Assert.Equal(new HeldValue(HeldValue.Constant, 1), At(body, code, "try")[0]);
        Assert.All(At(body, code, "filter").AddRange(At(body, code, "handler")), static held => Assert.NotEqual(HeldValue.Constant, held.Class));
        Assert.NotEqual(HeldValue.Constant, At(body, code, "after")[0].Class);
    }

    [Fact]
    public void RejectsAMissingMethod() => Assert.Throws<ArgumentNullException>("method", () => Flow.Find(null!));
}
