// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

// Two values with one number are equal, and values nothing proves equal have two numbers.
public sealed class WasmStraightLineValuesTests
{
    private const byte Eqz = 0x45;
    private const byte LessThan = 0x48;
    private const byte Add = 0x6A;
    private const byte Sub = 0x6B;
    private const byte Mul = 0x6C;
    private const byte Shl = 0x74;
    private const byte ShrU = 0x76;
    private const byte Rotl = 0x77;
    private const byte Add64 = 0x7C;
    private const byte Sub64 = 0x7D;
    private const byte Mul64 = 0x7E;
    private const byte Shl64 = 0x86;
    private const byte F64Add = 0xA0;
    private const byte Wrap = 0xA7;
    private const byte ExtendS = 0xAC;
    private const byte ExtendU = 0xAD;

    private readonly WasmStraightLineValues _values = new();

    [Fact]
    public void ALocalKeepsItsValueUntilItIsSetOrControlJoins()
    {
        var before = _values.Get(3);
        Assert.Equal(before, _values.Get(3));
        Assert.NotEqual(before, _values.Get(4));

        _values.Set(3, _values.Get(4));
        Assert.Equal(_values.Get(4), _values.Get(3));

        var set = _values.Get(3);
        _values.Join();
        Assert.NotEqual(set, _values.Get(3));
        Assert.NotEqual(_values.Get(4), _values.Get(3));
    }

    [Fact]
    public void SumsWithConstantsAreFollowed()
    {
        var i = _values.Get(0);
        var next = _values.Binary(Add, i, _values.Constant(1));

        Assert.NotEqual(i, next);
        Assert.Equal(i, _values.Binary(Sub, next, _values.Constant(1)));
        Assert.Equal(i, _values.Binary(Add, _values.Constant(-1), next));
        Assert.Equal(_values.Binary(Add, i, _values.Constant(3)), _values.Binary(Add, next, _values.Constant(2)));
        Assert.Equal(_values.Constant(5), _values.Binary(Sub, _values.Constant(7), _values.Constant(2)));
        // A difference from a constant is no sum with one.
        Assert.NotEqual(_values.Binary(Sub, _values.Constant(1), i), _values.Binary(Sub, i, _values.Constant(1)));
    }

    // 32-bit sums wrap at 32 bits and 64-bit ones do not.
    [Fact]
    public void SumsWrapAtTheirWidth()
    {
        var narrow = _values.Binary(Add, _values.Get(0), _values.Constant(int.MaxValue));
        Assert.Equal(_values.Binary(Add, _values.Get(0), _values.Constant(int.MinValue)), _values.Binary(Add, narrow, _values.Constant(1)));

        var wide = _values.Binary(Add64, _values.Get(1), _values.Constant((long)int.MaxValue));
        Assert.Equal(_values.Binary(Add64, _values.Get(1), _values.Constant(1L << 31)), _values.Binary(Add64, wide, _values.Constant(1L)));
        Assert.Equal(_values.Get(1), _values.Binary(Sub64, wide, _values.Constant((long)int.MaxValue)));
        Assert.NotEqual(_values.Constant(5), _values.Constant(5L));
        Assert.Equal(_values.Constant(5L), _values.Constant(5L));
    }

    [Fact]
    public void AnOperationOnEqualValuesIsEqualAndCommutesWhereItCan()
    {
        var (a, b) = (_values.Get(0), _values.Get(1));

        foreach (var opcode in new[] { Add, Mul, Add64, Mul64 })
        {
            Assert.Equal(_values.Binary(opcode, a, b), _values.Binary(opcode, b, a));
        }
        foreach (var opcode in new[] { Sub, Shl, ShrU, Sub64, Shl64 })
        {
            Assert.Equal(_values.Binary(opcode, a, b), _values.Binary(opcode, a, b));
            Assert.NotEqual(_values.Binary(opcode, a, b), _values.Binary(opcode, b, a));
        }
        Assert.NotEqual(_values.Binary(Add, a, b), _values.Binary(Mul, a, b));
    }

    [Fact]
    public void OnlyIntegerArithmeticAndTheAddressConversionsAreNumbered()
    {
        var (a, b) = (_values.Get(0), _values.Get(1));

        foreach (var opcode in new[] { LessThan, Rotl, F64Add })
        {
            Assert.NotEqual(_values.Binary(opcode, a, b), _values.Binary(opcode, a, b));
        }
        foreach (var opcode in new[] { Wrap, ExtendS, ExtendU })
        {
            Assert.Equal(_values.Unary(opcode, a), _values.Unary(opcode, a));
        }
        Assert.NotEqual(_values.Unary(ExtendS, a), _values.Unary(ExtendU, a));
        Assert.NotEqual(_values.Unary(Eqz, a), _values.Unary(Eqz, a));
        Assert.NotEqual(_values.Unknown(), _values.Unknown());
    }
}
