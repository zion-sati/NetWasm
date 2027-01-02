// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class OpenedCallsTests
{
    [Fact]
    public void TheBodyIsAsItWas()
    {
        var body = Lined(new CilBuilder().Return(), 0);

        Assert.Same(body, new OpenedCalls().Open(Root, body, [0]));
        Assert.Throws<ArgumentNullException>("body", () => new OpenedCalls().Open(Root, null!, []));
    }
}
