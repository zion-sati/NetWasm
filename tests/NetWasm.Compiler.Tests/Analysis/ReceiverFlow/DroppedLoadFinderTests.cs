// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class DroppedLoadFinderTests
{
    // Only a load through an address counts, and only where the very next instruction drops it.
    [Fact]
    public void ALoadThroughAnAddressDroppedAtOnceIsFoundByItsOffset()
    {
        Assert.Equal([2, 9], new DroppedLoadFinder().Find(
        [
            I(0, CilOperation.LoadArgument), I(1, CilOperation.Pop), I(2, CilOperation.LoadObject), I(4, CilOperation.Pop),
            I(5, CilOperation.LoadObject), I(6, CilOperation.LoadArgument), I(8, CilOperation.Pop),
            I(9, CilOperation.LoadObject), I(10, CilOperation.Pop), I(11, CilOperation.LoadObject),
        ]).Order());
        Assert.Empty(new DroppedLoadFinder().Find([]));
    }

    private static CilInstruction I(int offset, CilOperation operation) => new(offset, offset + 1, operation, new CilOperand.None());
}
