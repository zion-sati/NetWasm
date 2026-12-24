// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using static NetWasm.Compiler.Tests.Analysis.ReceiverFlow.ReceiverFlowBodyRootsTests;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class BodyMethodsTests
{
    [Fact]
    public void EachKeyWithABodyGivesItsMethodInOrder()
    {
        var bodies = new Dictionary<int, ManagedMethodBody> { [1] = Body(1), [2] = Body(2), [3] = Body(3) };

        Assert.Equal([bodies[3].Method, bodies[1].Method], BodyMethods.Of(bodies, [3, 9, 1]));
    }
}
