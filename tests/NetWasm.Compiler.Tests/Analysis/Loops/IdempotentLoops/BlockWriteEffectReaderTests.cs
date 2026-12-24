// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class BlockWriteEffectReaderTests
{
    // The loop's body starts at instruction 3; a write there starts with three operands.
    [Fact]
    public void AWritesOperandsAreTracedByTheirPositions()
    {
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Op(CilOperation.Nop).Op(CilOperation.CopyBlock).Op(CilOperation.InitializeBlock));
        var addresses = new Addresses { [(4, 2)] = new(1, 40), [(4, 3)] = new(2, 41), [(5, 0)] = new(4, 50) };

        var effects = Read(addresses, body, loop, 0, 0, 0, 0, 5, 3)!;

        Assert.Equal([1, 4], effects.Destinations.Order());
        Assert.Equal([2], effects.Sources);
        Assert.Equal([40, 41, 50], effects.Addresses.Order());
        Assert.All(addresses.Firsts, first => Assert.Equal(3, first));
    }

    [Fact]
    public void AnUntracedOperandIsUnknown()
    {
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Op(CilOperation.CopyBlock));

        Assert.Null(Read([], body, loop, 0, 0, 0, 3));
        Assert.Null(Read(new() { [(3, 0)] = new(1, 0) }, body, loop, 0, 0, 0, 3));
    }

    [Fact]
    public void AWriteNothingReachesIsUnknown()
    {
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Op(CilOperation.CopyBlock));

        Assert.Null(Read(new() { [(3, 0)] = new(1, 0), [(3, 1)] = new(2, 0) }, body, loop, 0, 0, 0));
    }

    [Theory]
    [InlineData(CilOperation.Nop)]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadVector128)]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.ConvertNativeInt)]
    [InlineData(CilOperation.ConvertNativeUInt)]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Subtract)]
    [InlineData(CilOperation.Multiply)]
    [InlineData(CilOperation.BitwiseAnd)]
    [InlineData(CilOperation.BitwiseOr)]
    [InlineData(CilOperation.BitwiseXor)]
    [InlineData(CilOperation.ShiftLeft)]
    [InlineData(CilOperation.ShiftRightSigned)]
    [InlineData(CilOperation.ShiftRightUnsigned)]
    [InlineData(CilOperation.Negate)]
    [InlineData(CilOperation.OnesComplement)]
    [InlineData(CilOperation.Pop)]
    [InlineData(CilOperation.Unaligned)]
    public void AnOperationWithoutAnEffectAddsNone(CilOperation operation)
    {
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Op(operation));

        var effects = Read([], body, loop)!;

        Assert.Empty(effects.Destinations);
        Assert.Empty(effects.Sources);
        Assert.Empty(effects.Addresses);
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.Divide)]
    [InlineData(CilOperation.AddChecked)]
    [InlineData(CilOperation.Duplicate)]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.StoreObject)]
    [InlineData(CilOperation.ConvertNumeric)]
    [InlineData(CilOperation.Branch)]
    public void AnyOtherOperationIsUnknown(CilOperation operation)
    {
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Op(operation));

        Assert.Null(Read([], body, loop));
    }

    // A checked conversion throws.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ANumericConversionHasNoEffectUnlessChecked(bool isChecked, bool expected)
    {
        var conversion = new CilOperand.NumericConversion(64, true, false, false, false) with { Checked = isChecked };
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Op(CilOperation.ConvertNumeric, conversion));

        Assert.Equal(expected, Read([], body, loop) is not null);
    }

    [Fact]
    public void TheProducersAreRequired() => Assert.Throws<ArgumentNullException>("producers",
        () => new BlockWriteEffectReader(new Operands(), new Addresses()).Read(null!, default));

    private static BlockWriteEffects? Read(Addresses addresses, CilMethodBody body, ConstantCountedLoop loop, params int[] depths) =>
        new BlockWriteEffectReader(new Operands(), addresses).Read(IdempotentLoopFixture.Producers(body, depths), loop);

    private sealed class Operands : IBlockWriteOperandReader
    {
        public BlockWriteOperands? Read(CilInstruction instruction) => instruction.Operation switch
        {
            CilOperation.InitializeBlock => new(0, null),
            CilOperation.CopyBlock => new(0, 1),
            _ => null,
        };
    }

    private sealed class Addresses : Dictionary<(int Consumer, int Slot), AddressedLocal>, IAddressedLocalTracer
    {
        public List<int> Firsts { get; } = [];

        public AddressedLocal? Trace(StackSlotProducers producers, int first, int consumer, int slot)
        {
            Firsts.Add(first);
            return TryGetValue((consumer, slot), out var local) ? local : null;
        }
    }
}
