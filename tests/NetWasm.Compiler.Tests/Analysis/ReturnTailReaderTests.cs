// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class ReturnTailReaderTests
{
    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadVector128)]
    [InlineData(CilOperation.LoadNull)]
    public void AValueLoadedAndReturnedIsAReturn(CilOperation load) => Assert.Equal([1, 2], Read(1, CilOperation.Pop, load, CilOperation.Return));

    [Fact]
    public void AReturnIsOne() => Assert.Equal([1], Read(1, CilOperation.LoadNull, CilOperation.Return));

    [Fact]
    public void NopsBeforeItAreLeftOut() => Assert.Equal([2, 3], Read(0, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocal, CilOperation.Return));

    [Fact]
    public void AnythingElseIsNone()
    {
        Assert.Empty(Read(0, CilOperation.Pop, CilOperation.Return));
        Assert.Empty(Read(0, CilOperation.LoadLocal, CilOperation.Pop, CilOperation.Return));
        Assert.Empty(Read(0, CilOperation.LoadLocal));
        Assert.Empty(Read(0, CilOperation.Nop));
    }

    private static IEnumerable<int> Read(int index, params CilOperation[] operations) =>
        new ReturnTailReader().Read([.. operations.Select(static (operation, at) => new CilInstruction(at, at + 1, operation, new CilOperand.None()))], index)
            .Select(static instruction => instruction.Offset);
}
