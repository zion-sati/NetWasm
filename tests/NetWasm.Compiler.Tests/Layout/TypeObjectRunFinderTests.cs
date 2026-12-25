// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class TypeObjectRunFinderTests
{
    [Fact]
    public void ObjectsSideBySideAreOneRun()
    {
        var finder = new TypeObjectRunFinder();

        Assert.Equal([new TypeObjectRun(64, 3, 8), new(96, 1, 8), new(200, 2, 8)], finder.Find([72, 64, 208, 80, 96, 200], 8));
        Assert.Empty(finder.Find([], 8));
    }

    [Fact]
    public void ItNeedsAddressesAndASize()
    {
        Assert.Throws<ArgumentNullException>("addresses", () => new TypeObjectRunFinder().Find(null!, 8));
        Assert.Throws<ArgumentOutOfRangeException>("size", () => new TypeObjectRunFinder().Find([], 0));
    }
}
