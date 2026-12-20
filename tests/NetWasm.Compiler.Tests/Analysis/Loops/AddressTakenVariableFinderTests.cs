// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The locals and arguments whose address a body takes.
public sealed class AddressTakenVariableFinderTests
{
    [Fact]
    public void FindsAddressedLocalsAndArguments()
    {
        var body = Body([], Local(CilOperation.LoadLocalAddress, 2), Local(CilOperation.LoadArgumentAddress, 1),
            Local(CilOperation.LoadLocal, 3), Local(CilOperation.LoadArgument, 0), Local(CilOperation.LoadLocalAddress, 2),
            Op(CilOperation.Return));

        Assert.Equal([(false, 2), (true, 1)], new AddressTakenVariableFinder().Find(body.Instructions).Order());
    }

    [Fact]
    public void BodyWithoutAddressesHasNone() =>
        Assert.Empty(new AddressTakenVariableFinder().Find(Body([], Local(CilOperation.LoadLocal, 0), Op(CilOperation.Return)).Instructions));
}
