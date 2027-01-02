// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class CallAddressLifetimeReaderTests
{
    private static readonly MethodInstanceModel Keeper = Method(1, Void, [To(Int32)]);

    [Fact]
    public void AnAddressOutlivesACallThatReturnsOrPutsItAway()
    {
        var reader = new CallAddressLifetimeReader(Carriers, new Answers<AddressedCallee>(new AddressedCallee(Keeper, false)));

        Assert.Equal([true, true, true, true, false, false],
            ((MethodInstanceModel[])[Keeper, Returning(Native), Returning(To(Int32)), Returning(View), Returning(Int32), Returning(Void)]).Select(reader.Outlives));
    }

    // A list builder's growth: a span over its own field lives in a local, and the one stored is an array's.
    [Fact]
    public void TheComposedReaderFollowsAGrowingCall()
    {
        var viewed = Method(3, View, [To(Int32)]);
        var rented = Method(4, View, [Object]);
        var constructor = Constructor(5, To(Int32));
        var (grow, look) = (Method(6, Void, [], Pair), Method(7, Void, [], Pair));
        var bodies = new Bodies(
            BodyOf(viewed, code => code.Argument(0).Call(constructor, CilOperation.NewObject).Op(CilOperation.Return)),
            BodyOf(constructor, static code => code.Argument(0).Argument(1).Op(CilOperation.StoreField, First).Op(CilOperation.Return)),
            BodyOf(grow, code => code.Argument(0).Op(CilOperation.LoadFieldAddress, Count).Call(viewed).Set(ViewLocal)
                .Argument(0).Op(CilOperation.LoadNull).Call(rented).Op(CilOperation.StoreField, Left).Op(CilOperation.Return)),
            BodyOf(look, code => code.Argument(0).Argument(0).Op(CilOperation.LoadFieldAddress, Count).Call(viewed)
                .Op(CilOperation.StoreField, Left).Op(CilOperation.Return)));
        var reader = CallAddressLifetimeReaderFactory.Create(bodies, new FieldLocalsKit.Intrinsics(), Graphs, Stacks, Called, Types, Types);

        Assert.False(reader.Outlives(grow));
        Assert.True(reader.Outlives(look));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var escapes = new Answers<AddressedCallee>();

        Assert.Throws<ArgumentNullException>(() => new CallAddressLifetimeReader(null!, escapes));
        Assert.Throws<ArgumentNullException>(() => new CallAddressLifetimeReader(Carriers, null!));
        Assert.Throws<ArgumentNullException>(() => new CallAddressLifetimeReader(Carriers, escapes).Outlives(null!));
    }

    private static MethodInstanceModel Returning(CliTypeIdentity type) => Method(2, type, [To(Int32)]);
}
