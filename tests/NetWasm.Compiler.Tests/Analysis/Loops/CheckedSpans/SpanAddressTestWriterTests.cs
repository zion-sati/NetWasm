// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.CheckedSpans;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.CheckedSpans;

public sealed class SpanAddressTestWriterTests
{
    [Fact]
    public void ASpanIsTestedOnceForAllItsAccesses()
    {
        var written = new SpanAddressTestWriter(new Methods()).Write([new(7, 1, 2, Integer), new(9, 1, 2, Integer)]);

        Assert.Equal(TestOf(1, 2), Shape(written.Failure));
        Assert.Equal([7, 9], written.Marks.Keys.Order());
        Assert.All(written.Marks.Values, static mark => Assert.Equal(Call(NonZero), Assert.Single(mark)));
        Assert.Empty(written.Arrays);
    }

    [Fact]
    public void TheLoopIsEnteredByOneBranchForAllItsSpans()
    {
        var written = new SpanAddressTestWriter(new Methods()).Write([new(7, 1, 2, Integer), new(9, 3, 4, Integer), new(11, 5, 4, Integer)]);

        Assert.Equal([.. TestOf(1, 2), .. TestOf(3, 4), Or, .. TestOf(5, 4), Or], Shape(written.Failure));
        // What one test pushes on top of the result of those before it.
        Assert.Equal(4, written.Stack);
    }

    // Of 4 bytes an element, by the width of an address. A first address below zero is as far from the end of the address space.
    [Theory]
    [InlineData(32, 0, 1, true)]
    [InlineData(64, 0, 1, true)]
    [InlineData(32, 0, 0, false)]
    [InlineData(64, 0, 0, true)]
    [InlineData(32, 4096, 0, false)]
    [InlineData(64, 4096, 0, false)]
    [InlineData(32, 4096, 100, false)]
    [InlineData(64, 4096, 100, false)]
    [InlineData(32, 4096, -1, true)]
    [InlineData(64, 4096, -1, false)]
    [InlineData(32, 4096, int.MinValue, true)]
    [InlineData(64, 4096, int.MinValue, false)]
    [InlineData(32, -16, 3, false)]
    [InlineData(64, -16, 3, false)]
    [InlineData(32, -16, 5, true)]
    [InlineData(64, -16, 5, true)]
    public void ASpanWithAPlaceAtAddressZeroFails(int width, long first, int length, bool expected) =>
        Assert.Equal(expected, Fails(width, unchecked((ulong)first) & Mask(width), length, sizeof(int)));

    // The places the check lets through are those below the length read without its sign.
    [Theory]
    [InlineData(32)]
    [InlineData(64)]
    public void ASpanPassesOnlyWhereItsPlacesEndWithinTheAddressSpace(int width)
    {
        var end = (UInt128)1 << width;
        long[] firsts = [0, 1, 2, 3, 4, 8, 4096, int.MaxValue, uint.MaxValue, 1L << 34, -1, -2, -3, -4, -8, -12, -4096, int.MinValue, long.MinValue];
        int[] lengths = [0, 1, 2, 3, 4, 5, 1024, 1025, 1 << 30, int.MaxValue, int.MinValue, int.MinValue + 1, -4096, -2, -1];
        foreach (var first in firsts.Select(first => unchecked((ulong)first) & Mask(width)))
        {
            foreach (var length in lengths)
            {
                foreach (var size in (int[])[1, 2, 3, 4, 8, 12, 4096, int.MaxValue])
                {
                    var places = unchecked((uint)length);
                    var within = first != 0 && first + ((UInt128)places * (uint)size) <= end;
                    // Without a place, either way is right.
                    if (places > 0) Assert.Equal(!within, Fails(width, first, length, size));
                }
            }
        }
    }

    private static ulong Mask(int width) => width == 32 ? uint.MaxValue : ulong.MaxValue;

    // What the test pushes where the span's address and length are these, as wasm runs it with addresses of so many bits.
    private static bool Fails(int width, ulong first, int length, int size)
    {
        var values = new Stack<ulong>();
        // An int32 is kept with its high bits clear, which is what taking it for a native unsigned one gives.
        foreach (var instruction in new SpanAddressTestWriter(new Methods()).Write([new(7, 1, 2, Integer)]).Failure)
        {
            switch (instruction)
            {
                case { Operation: CilOperation.ConvertNativeUInt }: continue;
                case { Operation: CilOperation.SizeOf }: values.Push((uint)size); continue;
                case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 constant }: values.Push(unchecked((uint)constant.Value)); continue;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 1 } }: values.Push(first); continue;
                case { Operation: CilOperation.LoadLocal }: values.Push(unchecked((uint)length)); continue;
            }
            var right = values.Pop();
            var left = values.Pop();
            // The length less one is an int32 on both widths; what follows has the width of an address.
            var bits = values.Count == 0 && instruction.Operation == CilOperation.Subtract ? 32 : width;
            values.Push(Mask(bits) & unchecked(instruction.Operation switch
            {
                CilOperation.Add => left + right,
                CilOperation.Subtract => left - right,
                CilOperation.DivideUnsigned => left / right,
                CilOperation.CompareGreaterThanUnsigned => left > right ? 1UL : 0,
                CilOperation.CompareGreaterThanSigned => Signed(left, width) > Signed(right, width) ? 1UL : 0,
                var other => throw new InvalidOperationException(other.ToString()),
            }));
        }
        return Assert.Single(values) != 0;
    }

    private static long Signed(ulong value, int width) => width == 32 ? unchecked((int)value) : unchecked((long)value);

    [Fact]
    public void RejectsMissingInputs() => Assert.Throws<ArgumentNullException>(() => { _ = new SpanAddressTestWriter(null!); });

    private static readonly (CilOperation, CilOperand) Or = (CilOperation.BitwiseOr, new CilOperand.None());

    // The address may be zero at a place of the span: its first element and as many past it as the length has less one.
    private static (CilOperation, CilOperand)[] TestOf(int span, int length)
    {
        var test = new List<CilInstruction>();
        void Add(CilOperation operation, CilOperand? operand) => test.Add(new(0, 1, operation, operand ?? new CilOperand.None()));
        NonZeroAddressRange.PushMayHoldZero(Add, () => test.Add(I(CilOperation.LoadLocal, span)), () =>
            {
                test.Add(I(CilOperation.LoadLocal, length));
                test.Add(I(CilOperation.LoadInt32, 1));
                test.Add(I(CilOperation.Subtract));
            }, Integer);
        return Shape(test);
    }

    private static (CilOperation, CilOperand)[] Shape(IEnumerable<CilInstruction> code) =>
        [.. code.Select(static instruction => (instruction.Operation, instruction.Operand))];
}
