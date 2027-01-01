// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class InlinedCallItemReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);

    // An intrinsic the runtime answers may need an import the program does not have.
    [Fact]
    public void OnlyACallWhoseCodeIsWrittenInItsPlaceIsHeld()
    {
        var (length, seed, ordinary) = (Method(0x06000002), Method(0x06000003), Method(0x06000004));
        var intrinsics = new Intrinsics(new()
        {
            [length.Definition.Key] = RuntimeIntrinsic.StringLength,
            [seed.Definition.Key] = RuntimeIntrinsic.RandomSeed,
        });

        Assert.Equal([CalledMethods.ItemOf(length)], new InlinedCallItemReader(new CalledMethods(length, seed, ordinary)).Read(
            EditedMethodFixtures.Analysis(Caller), NoSites, Program(), EditedMethodFixtures.Metadata(intrinsics: intrinsics)));
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.GetArrayDataReference, true)]
    [InlineData(RuntimeIntrinsic.AllocateUninitializedArray, true)]
    [InlineData(RuntimeIntrinsic.FloatingSquareRoot, true)]
    [InlineData(RuntimeIntrinsic.ArrayRank, false)]
    public void WhatTheCodeNeedsBesidesInstructionsDecides(RuntimeIntrinsic intrinsic, bool isHeld)
    {
        var called = Method(0x06000002);

        Assert.Equal(isHeld, new InlinedCallItemReader(new CalledMethods(called)).Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(),
            EditedMethodFixtures.Metadata(intrinsics: new Intrinsics(new() { [called.Definition.Key] = intrinsic }))).Any());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new InlinedCallItemReader(new CalledMethods());

        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(), null!));
        Assert.Throws<ArgumentNullException>("calls", () => new InlinedCallItemReader(null!));
    }

    private sealed class Intrinsics(Dictionary<EntityKey, RuntimeIntrinsic> intrinsics) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic) => intrinsics.TryGetValue(method, out intrinsic);
    }
}
