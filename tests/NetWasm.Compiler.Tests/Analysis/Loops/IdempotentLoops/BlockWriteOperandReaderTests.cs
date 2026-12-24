// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class BlockWriteOperandReaderTests
{
    private static readonly EntityKey Method = new(new("fixture"), 0x06000001);

    [Theory]
    [InlineData(CilOperation.InitializeBlock, 0, null)]
    [InlineData(CilOperation.CopyBlock, 0, 1)]
    public void AnOpcodesDestinationIsItsFirstOperand(CilOperation operation, int destination, int? source) =>
        Assert.Equal(new(destination, source), Read(new(0, 1, operation, new CilOperand.None()), null));

    // Fill(destination, count, value) and Copy(source, destination, count).
    [Theory]
    [InlineData(RuntimeIntrinsic.NativeMemoryFill, 0, null)]
    [InlineData(RuntimeIntrinsic.NativeMemoryCopy, 1, 0)]
    public void ANativeMemoryCallsOperandsAreItsParameters(RuntimeIntrinsic intrinsic, int destination, int? source) =>
        Assert.Equal(new(destination, source), Read(Call(), intrinsic));

    [Fact]
    public void AnythingElseIsNoBlockWrite()
    {
        Assert.Null(Read(Call(), null));
        Assert.Null(Read(Call(), default(RuntimeIntrinsic)));
        Assert.Null(Read(new(0, 1, CilOperation.Nop, new CilOperand.None()), null));
    }

    [Fact]
    public void AnInstructionIsRequired() =>
        Assert.Throws<ArgumentNullException>("instruction", () => Read(null!, null));

    private static CilInstruction Call() => new(0, 1, CilOperation.Call, new CilOperand.Entity(Method));

    private static BlockWriteOperands? Read(CilInstruction instruction, RuntimeIntrinsic? intrinsic) =>
        new BlockWriteOperandReader(new Intrinsics(intrinsic)).Read(instruction);

    private sealed class Intrinsics(RuntimeIntrinsic? answer) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            Assert.Equal(Method, method);
            intrinsic = answer.GetValueOrDefault();
            return answer is not null;
        }
    }
}
