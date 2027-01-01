// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Queries;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class EveryQueryPromiseReaderTests
{
    [Fact]
    public void EachMayGain()
    {
        var body = Lined(new CilBuilder().Return(), 0);

        Assert.Equal([true, true], new EveryQueryPromiseReader().Read(body, body, [[1], [2]]));
        Assert.Empty(new EveryQueryPromiseReader().Read(body, body, []));
    }
}
