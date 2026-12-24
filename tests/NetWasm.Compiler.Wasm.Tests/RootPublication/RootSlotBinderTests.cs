// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class RootSlotBinderTests
{
    private static ImmutableArray<RootSource?> Bind(MethodRootMap map, params RootSource[] roots) =>
        new RootSlotBinder().Bind(map, [.. roots]);

    [Fact]
    public void EachRootGoesToItsSlotAndTheOtherSlotsHoldNone()
    {
        var bound = Bind(RootPublicationFixtures.Map((RootPublicationFixtures.A, 0), (RootPublicationFixtures.B, 2)),
            RootPublicationFixtures.A, RootPublicationFixtures.B);

        Assert.Equal(new RootSource?[] { RootPublicationFixtures.A, null, RootPublicationFixtures.B }, bound.ToArray());
    }

    [Fact]
    public void NoRootsLeaveEverySlotWithNone()
    {
        Assert.Equal(new RootSource?[] { null, null }, Bind(RootPublicationFixtures.Map((RootPublicationFixtures.A, 1))).ToArray());
        Assert.Empty(Bind(RootPublicationFixtures.Map()));
    }

    [Fact]
    public void ARootWithNoSlotIsRejected()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            Bind(RootPublicationFixtures.Map((RootPublicationFixtures.A, 0)), RootPublicationFixtures.B));

        Assert.Contains("has no valid physical slot", failure.Message);
    }

    [Fact]
    public void ARootWithANegativeSlotIsRejected()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            Bind(RootPublicationFixtures.Map((RootPublicationFixtures.A, 0), (RootPublicationFixtures.B, -1)), RootPublicationFixtures.B));

        Assert.Contains("has no valid physical slot", failure.Message);
    }

    [Fact]
    public void TwoRootsInOneSlotAreRejected()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            Bind(RootPublicationFixtures.Map((RootPublicationFixtures.A, 0), (RootPublicationFixtures.B, 0)),
                RootPublicationFixtures.A, RootPublicationFixtures.B));

        Assert.Contains("Multiple live root sources use physical slot 0", failure.Message);
    }
}
