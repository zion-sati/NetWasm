// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class CallLineOwnerFinderTests
{
    [Fact]
    public void AQuerysOwnLinesAreItsOwners()
    {
        var body = Lined(new CilBuilder().Return(), 0);

        Assert.Equal([[4], [7, 9]], new CallLineOwnerFinder().Find(body, [new([0], [4]), new([1], [7, 9])]));
        Assert.Throws<ArgumentNullException>("body", () => new CallLineOwnerFinder().Find(null!, []));
    }
}
