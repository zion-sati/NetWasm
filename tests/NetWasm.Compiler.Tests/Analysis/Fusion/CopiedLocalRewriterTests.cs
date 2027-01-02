// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ShownBodies;

public sealed class CopiedLocalRewriterTests
{
    private static CilMethodBody Body(IntegerCode code) =>
        code.Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]) with { InitializesLocals = true };

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new CopiedLocalRewriter(new CopiedLocalFinder(new NonFallthroughEntryFinder(), new LocalUseReader())).Rewrite(body);

    private static string Rewritten(IntegerCode code)
    {
        var body = Body(code);
        var rewritten = Rewrite(body);
        IntegerCode.Validate(rewritten);
        for (var a = -1; a < 4; a++) Assert.Equal(IntegerCode.Run(body, a, 5, 7), IntegerCode.Run(rewritten, a, 5, 7));
        return Show(rewritten);
    }

    // As an iterator's current value goes from its local to the field's, and to the loop's variable.
    [Fact]
    public void ACopyOfACopyIsReadAsTheFirst() =>
        Assert.Equal("LoadArgument:0 StoreLocal:0 LoadLocal:0 LoadLocal:0 Add Return", Rewritten(new IntegerCode()
            .Arg(0).Store(0).Load(0).Store(1).Load(1).Store(2).Load(2).Load(1).Op(CilOperation.Add).Op(CilOperation.Return)));

    // Each arm copies for itself.
    [Fact]
    public void EveryCopyOfALocalGoesWithIt() =>
        Assert.Equal("LoadArgument:0 StoreLocal:0 LoadArgument:1 StoreLocal:2 LoadArgument:0 BranchIfTrue->8 LoadLocal:0 Return LoadLocal:2 Return",
            Rewritten(new IntegerCode().Arg(0).Store(0).Arg(1).Store(2).Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Load(0).Store(1).Load(1).Op(CilOperation.Return)
                .Label("other").Load(2).Store(1).Load(1).Op(CilOperation.Return)));

    // A store of something else is read by nothing once the copies are, and stays for the rule that drops it.
    [Fact]
    public void AnotherStoreOfTheLocalStays() =>
        Assert.Equal("LoadInt32 StoreLocal:1 LoadLocal:0 Return",
            Rewritten(new IntegerCode().Ld(9).Store(1).Load(0).Store(1).Load(1).Op(CilOperation.Return)));

    // `fixed` copies the array's local into the pinned one, which alone may keep the array where the pointer points.
    [Fact]
    public void ACopyThatPinsStays()
    {
        var body = Body(new IntegerCode().Arg(0).Store(0).Load(0).Store(1).Load(1).Op(CilOperation.Return)) with { PinnedLocals = [1] };

        Assert.Same(body, Rewrite(body));
    }

    // The pinned local still holds what the copy did.
    [Fact]
    public void ACopyOfAPinnedLocalGoes() =>
        Assert.Equal("LoadArgument:0 StoreLocal:0 LoadLocal:0 Return", Show(Rewrite(
            Body(new IntegerCode().Arg(0).Store(0).Load(0).Store(1).Load(1).Op(CilOperation.Return)) with { PinnedLocals = [0] })));

    public static TheoryData<string> Kept() =>
        ["source stored", "copy stored", "read elsewhere", "copy entered", "source address", "copy address", "itself", "not a load", "first", "smaller"];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLocalIsKept(string why)
    {
        var code = new IntegerCode();
        code = why switch
        {
            "source stored" => code.Load(0).Store(1).Ld(4).Store(0).Load(1),
            "copy stored" => code.Load(0).Store(1).Load(1).Op(CilOperation.Pop).Ld(4).Store(1).Load(1),
            "read elsewhere" => code.Load(0).Store(1).Go(CilOperation.Branch, "next").Label("next").Load(1),
            "copy entered" => code.Ld(1).Go(CilOperation.Branch, "store").Load(0).Label("store").Store(1).Load(1),
            "source address" => code.Op(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Load(0).Store(1).Load(1),
            "copy address" => code.Op(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Load(0).Store(1).Load(1),
            "itself" => code.Load(1).Store(1).Load(1),
            "first" => code.Label("store").Store(1).Load(1),
            _ => code.Arg(0).Store(1).Load(1),
        };
        if (why == "smaller") code = new IntegerCode().Load(0).Store(1).Load(1);
        var body = Body(code.Op(CilOperation.Return));
        if (why == "smaller")
        {
            body = body with { LocalSignatureTypes = body.LocalSignatureTypes.SetItem(1, CliTypeIdentity.Primitive("i1", CliValueKind.I4)) };
        }

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new CopiedLocalFinder(null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new CopiedLocalFinder(new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => new CopiedLocalFinder(new NonFallthroughEntryFinder(), new LocalUseReader()).Find(null!));
        Assert.Throws<ArgumentNullException>(() => new CopiedLocalRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
