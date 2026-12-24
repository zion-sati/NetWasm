// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// IL as written, but for its tokens: a string literal's is an offset into a heap, and a reference's a row, that an edit to
/// another body may move. An opcode this scan does not know ends it, and the rest is taken byte for byte, so a token moved
/// there reads as a change.
/// </summary>
internal sealed class IlContentWriter : IIlContentWriter
{
    public void Write(IBufferWriter<byte> content, MetadataReader reader, byte[] il, IEntityFingerprinter entities)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(il);
        ArgumentNullException.ThrowIfNull(entities);
        var start = 0;
        var position = 0;
        while (position < il.Length)
        {
            var opcode = il[position];
            if (opcode == 0x45) // switch
            {
                if (position + 5 > il.Length) break;
                var count = BinaryPrimitives.ReadInt32LittleEndian(il.AsSpan(position + 1));
                if (count < 0 || count > (il.Length - position) / 4) break;
                position += 5 + count * 4;
                continue;
            }
            var wide = opcode == 0xFE;
            if (wide && position + 1 >= il.Length) break;
            var size = wide ? TwoByteOperandSize(il[position + 1]) : OneByteOperandSize(opcode);
            if (size < 0) break;
            position += wide ? 2 : 1;
            if (position + size <= il.Length && (wide ? TwoByteTakesToken(il[position - 1]) : OneByteTakesToken(opcode)))
            {
                content.Write(il.AsSpan(start, position - start));
                WriteToken(content, reader, BinaryPrimitives.ReadInt32LittleEndian(il.AsSpan(position)), entities);
                start = position + size;
            }
            position += size;
        }
        content.Write(il.AsSpan(start));
    }

    private static void WriteToken(IBufferWriter<byte> content, MetadataReader reader, int token, IEntityFingerprinter entities)
    {
        var handle = MetadataTokens.Handle(token);
        if (handle.Kind == HandleKind.UserString)
        {
            var text = reader.GetUserString((UserStringHandle)handle);
            BinaryPrimitives.WriteInt32LittleEndian(content.GetSpan(4), text.Length);
            content.Advance(4);
            content.Write(MemoryMarshal.AsBytes(text.AsSpan()));
            return;
        }
        BinaryPrimitives.WriteUInt128LittleEndian(content.GetSpan(16), entities.Fingerprint((EntityHandle)handle));
        content.Advance(16);
    }

    // The opcodes whose operand is a token: a method, field, type, signature or string.
    internal static bool OneByteTakesToken(byte opcode) => opcode is
        0x27 or 0x28 or 0x29 or           // jmp, call, calli
        >= 0x6F and <= 0x75 or            // callvirt .. isinst, ldstr among them
        0x79 or                           // unbox
        >= 0x7B and <= 0x81 or            // field access, stobj
        0x8C or 0x8D or 0x8F or           // box, newarr, ldelema
        >= 0xA3 and <= 0xA5 or            // ldelem, stelem, unbox.any
        0xC2 or 0xC6 or 0xD0;             // refanyval, mkrefany, ldtoken

    internal static bool TwoByteTakesToken(byte opcode) => opcode is
        0x06 or 0x07 or                   // ldftn, ldvirtftn
        0x15 or 0x16 or 0x1C;             // initobj, constrained., sizeof

    internal static int OneByteOperandSize(byte opcode) => opcode switch
    {
        <= 0x0D => 0,
        <= 0x13 => 1,             // ldarg.s .. stloc.s
        <= 0x1E => 0,             // ldnull, ldc.i4.m1 .. ldc.i4.8
        0x1F => 1,                // ldc.i4.s
        0x20 or 0x22 => 4,        // ldc.i4, ldc.r4
        0x21 or 0x23 => 8,        // ldc.i8, ldc.r8
        0x24 => -1,
        0x25 or 0x26 => 0,        // dup, pop
        0x27 or 0x28 or 0x29 => 4, // jmp, call, calli
        0x2A => 0,                // ret
        <= 0x37 => 1,             // short branches
        <= 0x44 => 4,             // long branches
        <= 0x6E => 0,             // indirect loads/stores, arithmetic, conversions
        <= 0x75 => 4,             // callvirt .. isinst
        0x76 => 0,                // conv.r.un
        0x77 or 0x78 => -1,
        0x79 => 4,                // unbox
        0x7A => 0,                // throw
        <= 0x81 => 4,             // field access, stobj
        <= 0x8B => 0,             // conv.ovf.*.un
        0x8C or 0x8D => 4,        // box, newarr
        0x8E => 0,                // ldlen
        0x8F => 4,                // ldelema
        <= 0xA2 => 0,             // typed ldelem/stelem
        <= 0xA5 => 4,             // ldelem, stelem, unbox.any
        <= 0xB2 => -1,
        <= 0xBA => 0,             // conv.ovf.*
        <= 0xC1 => -1,
        0xC2 => 4,                // refanyval
        0xC3 => 0,                // ckfinite
        0xC4 or 0xC5 => -1,
        0xC6 => 4,                // mkrefany
        <= 0xCF => -1,
        0xD0 => 4,                // ldtoken
        <= 0xDC => 0,             // conversions and checked arithmetic
        0xDD => 4,                // leave
        0xDE => 1,                // leave.s
        0xDF or 0xE0 => 0,        // stind.i, conv.u
        _ => -1,
    };

    internal static int TwoByteOperandSize(byte opcode) => opcode switch
    {
        <= 0x05 => 0,             // arglist, ceq .. clt.un
        0x06 or 0x07 => 4,        // ldftn, ldvirtftn
        0x08 => -1,
        <= 0x0E => 2,             // ldarg .. stloc
        0x0F => 0,                // localloc
        0x10 => -1,
        0x11 => 0,                // endfilter
        0x12 => 1,                // unaligned.
        0x13 or 0x14 => 0,        // volatile., tail.
        0x15 or 0x16 => 4,        // initobj, constrained.
        0x17 or 0x18 => 0,        // cpblk, initblk
        0x19 => 1,                // no.
        0x1A => 0,                // rethrow
        0x1B => -1,
        0x1C => 4,                // sizeof
        0x1D or 0x1E => 0,        // refanytype, readonly.
        _ => -1,
    };
}
