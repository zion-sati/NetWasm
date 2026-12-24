// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;
using static NetWasm.Compiler.Wasm.Tests.LazyFrames.LazyFrameFixtures;

namespace NetWasm.Compiler.Wasm.Tests.LazyFrames;

public sealed class UnpublishedReturnFinderTests
{
    private static bool Find(params int[] publishing) => new UnpublishedReturnFinder().Find(
        Branching(), [.. System.Linq.Enumerable.Select(publishing, static id => new StructuredBlockId(id))]);

    [Fact]
    public void FindsAPathThatPublishesNothing() => Assert.True(Find(1));

    [Theory]
    [InlineData(new int[] { 0 })]
    [InlineData(new int[] { 1, 2 })]
    public void FindsNoneWhereEveryPathPublishes(int[] publishing) => Assert.False(Find(publishing));
}
