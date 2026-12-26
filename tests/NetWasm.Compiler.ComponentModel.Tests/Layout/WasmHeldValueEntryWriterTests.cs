// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

// The code itself. WasmHeldValuesTests runs it at both ends of memory and of the address space.
public sealed class WasmHeldValueEntryWriterTests
{
    private const byte F32 = 0x7D;
    private const byte F64 = 0x7C;

    private static readonly byte[] Load = [0x28, 2, 12];
    private static readonly byte[] Size = [0x3F, 0, I64Const, 16, 0x86];

    [Fact]
    public void ALoadTheLoopStartsWithNeedsNoGuard() =>
        Assert.Equal(Code(Get(1), Load, Set(7)), Write(WasmHeldValueGuard.None, new(0x28, 4, false, true, I32, 12)));

    // (long)(uint)base + 16 <= (long)(uint)memory.size << 16: no 32-bit sum or product wraps.
    [Fact]
    public void A32BitAddressIsComparedIn64Bits() =>
        Assert.Equal(
            Code(
                Get(1), Tee(9), Op(0xAD, I64Const, 16, 0x7C), Op(0x3F, 0, 0xAD, I64Const, 16, 0x86, 0x58),
                Op(If, I32), Get(9), Load, Op(Else, I32Const, 0, End), Set(7)),
            Write(WasmHeldValueGuard.Memory32, new(0x28, 4, false, true, I32, 12)));

    // base <= size - 16 && size >= 16: a sum of 64-bit addresses could wrap.
    [Fact]
    public void A64BitAddressIsComparedWithWhatTheOffsetLeaves() =>
        Assert.Equal(
            Code(
                Get(1), Tee(9), Size, Op(I64Const, 16, 0x7D, 0x58), Size, Op(I64Const, 16, 0x5A, 0x71),
                Op(If, I32), Get(9), Load, Op(Else, I32Const, 0, End), Set(7)),
            Write(WasmHeldValueGuard.Memory64, new(0x28, 4, false, true, I32, 12)));

    // The place is loaded where its last byte lies in memory, however large memory is: 65,536 pages, the most a memory with
    // 32-bit addresses has, end where such an address wraps.
    [Theory]
    [InlineData(WasmHeldValueGuard.Memory32, 65536, 0xFFFFFFF0, true)]
    [InlineData(WasmHeldValueGuard.Memory32, 65536, 0xFFFFFFF1, false)]
    [InlineData(WasmHeldValueGuard.Memory32, 65536, 0xFFFFFFFF, false)]
    [InlineData(WasmHeldValueGuard.Memory32, 65536, 0, true)]
    [InlineData(WasmHeldValueGuard.Memory32, 65535, 0xFFFEFFF0, true)]
    [InlineData(WasmHeldValueGuard.Memory32, 65535, 0xFFFEFFF1, false)]
    [InlineData(WasmHeldValueGuard.Memory32, 0, 0, false)]
    [InlineData(WasmHeldValueGuard.Memory64, 65536, 0xFFFFFFF0, true)]
    [InlineData(WasmHeldValueGuard.Memory64, 65536, 0xFFFFFFF1, false)]
    [InlineData(WasmHeldValueGuard.Memory64, 65536, ulong.MaxValue, false)]
    [InlineData(WasmHeldValueGuard.Memory64, 0, 0, false)]
    public void TheGuardHoldsWhereThePlaceLiesInMemory(WasmHeldValueGuard guard, ulong pages, ulong address, bool lies) =>
        Assert.Equal(lies, Evaluate(Write(guard, new(0x28, 4, false, true, I32, 12)).AsSpan(Code(Get(1), Tee(9)).Length), pages, address));

    // The place's end needs more than one byte from 64 on, where the seventh bit would read as a sign.
    [Theory]
    [InlineData(59, new byte[] { 0x3F })]
    [InlineData(60, new byte[] { 0xC0, 0x00 })]
    [InlineData(uint.MaxValue, new byte[] { 0x83, 0x80, 0x80, 0x80, 0x10 })]
    public void ThePlacesEndIsAPositiveConstant(uint offset, byte[] end) =>
        Assert.Equal(
            Code(Get(1), Tee(9), Op(0xAD, I64Const), end, Op(0x7C)),
            Write(WasmHeldValueGuard.Memory32, new(0x28, 4, false, true, I32, offset))[..(6 + end.Length + 1)]);

    [Theory]
    [InlineData(I32, new byte[] { I32Const, 0 })]
    [InlineData(I64, new byte[] { I64Const, 0 })]
    [InlineData(F32, new byte[] { 0x43, 0, 0, 0, 0 })]
    [InlineData(F64, new byte[] { 0x44, 0, 0, 0, 0, 0, 0, 0, 0 })]
    public void OutsideMemoryTheValueIsZero(byte type, byte[] zero) =>
        Assert.Equal(
            Code(Op(Else), zero, Op(End), Set(7)),
            Write(WasmHeldValueGuard.Memory32, new(0x28, 4, false, true, type, 12))[^(zero.Length + 4)..]);

    [Fact]
    public void RejectsAMissingEntry() => Assert.Throws<ArgumentNullException>(() => new WasmHeldValueEntryWriter().Write(null!));

    // The condition's value, up to the if, with the base on the stack.
    private static bool Evaluate(ReadOnlySpan<byte> code, ulong pages, ulong address)
    {
        var stack = new Stack<ulong>([address]);
        for (var at = 0; code[at] != If; at++)
        {
            switch (code[at])
            {
                case 0xAD: // i64.extend_i32_u
                    stack.Push((uint)stack.Pop());
                    break;
                case 0x3F:
                    stack.Push(pages);
                    at++;
                    break;
                case I64Const:
                    stack.Push(code[++at]);
                    break;
                default:
                    var right = stack.Pop();
                    var left = stack.Pop();
                    stack.Push(code[at] switch
                    {
                        0x7C => left + right,
                        0x7D => left - right,
                        0x86 => left << (int)right,
                        0x58 => left <= right ? 1UL : 0,
                        0x5A => left >= right ? 1UL : 0,
                        0x71 => left & right,
                        var opcode => throw new InvalidOperationException($"0x{opcode:X2}"),
                    });
                    break;
            }
        }
        return stack.Single() != 0;
    }

    private static byte[] Write(WasmHeldValueGuard guard, WasmMemoryAccess access) =>
        new WasmHeldValueEntryWriter().Write(new(Get(1), Load, access, 7, guard, 9));
}
