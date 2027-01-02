// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EveryCalledMethodReaderTests
{
    [Fact]
    public void EachReadersCallsAreGiven()
    {
        var (first, second) = (Method(0x06000002), Method(0x06000003));

        Assert.Equal([first.Definition, second.Definition], new EveryCalledMethodReader(new CalledMethods(first), new CalledMethods(second))
            .Read(EditedMethodFixtures.Analysis(Method(0x06000001)), NoSites, EditedMethodFixtures.Metadata()).Select(static call => call.Method));
        Assert.Throws<ArgumentNullException>("readers", () => new EveryCalledMethodReader(null!));
    }
}
