// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// SpanHelpers.SequenceEqual tests its length at run time before it compares. Where the length is known, as in
// `name.SequenceEqual("unitPrice"u8)` or `text.StartsWith("null")`, desktop .NET's JIT compares the two blocks in place, and so
// does this: in as few reads as cover the length, the last of which may overlap the one before it, whose differences are
// or'ed together. An unaligned read checks nothing, as the method's own reads of two bytes and more don't; the single byte of
// an odd length is read with the check for address 0 that the method makes there.
internal sealed class KnownLengthSequenceEqualRewriter(
    IKnownLengthCallFinder calls, IReplacedInstructionSplicer splicer, bool enabled) : IMethodRewriteRule
{
    // Four reads of each block.
    internal const int MaximumLength = 32;

    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt16 = CliTypeIdentity.Primitive("u2", CliValueKind.I4);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(Byte);

    private readonly IKnownLengthCallFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IReplacedInstructionSplicer _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var (first, second) = (body.Locals.Length, body.Locals.Length + 1);
        Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>>? replaced = null;
        foreach (var (call, length) in _calls.Find(body, "SequenceEqual"))
        {
            if (length is >= 0 and <= MaximumLength) (replaced ??= [])[call] = Comparison((int)length, first, second);
        }
        return replaced is null ? body : _splicer.Splice(body with
        {
            Locals = [.. body.Locals, Reference.StackKind, Reference.StackKind],
            LocalSignatureTypes = [.. body.LocalSignatureTypes, Reference, Reference],
            // The differences so far, the first block's value, and the second's address with an offset, for three operands taken.
            MaxStack = body.MaxStack + 1,
        }, replaced);
    }

    private static ImmutableArray<(CilOperation, CilOperand)> Comparison(int length, int first, int second)
    {
        var none = new CilOperand.None();
        var code = ImmutableArray.CreateBuilder<(CilOperation, CilOperand)>();
        code.Add((CilOperation.Pop, none));
        code.Add((CilOperation.StoreLocal, new CilOperand.Index(second)));
        code.Add((CilOperation.StoreLocal, new CilOperand.Index(first)));
        var reads = Reads(length);
        foreach (var (type, offset) in reads)
        {
            Read(first, type, offset);
            Read(second, type, offset);
            if (reads.Length > 1) code.Add((CilOperation.BitwiseXor, none));
            if (offset != 0) code.Add((CilOperation.BitwiseOr, none));
        }
        if (reads.Length != 1)
        {
            code.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
            if (reads.Length == 0) code.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
            else if (reads[0].Type == Int64) code.Add((CilOperation.ConvertInt64, none));
        }
        code.Add((CilOperation.CompareEqual, none));
        return code.ToImmutable();

        void Read(int block, CliTypeIdentity type, int offset)
        {
            code.Add((CilOperation.LoadLocal, new CilOperand.Index(block)));
            if (offset != 0)
            {
                code.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(offset)));
                code.Add((CilOperation.ConvertNativeInt, none));
                code.Add((CilOperation.Add, none));
            }
            if (type != Byte) code.Add((CilOperation.Unaligned, new CilOperand.Index(1)));
            code.Add((CilOperation.LoadObject, new CilOperand.TypeIdentity(type)));
        }
    }

    // The reads that cover a length, by type and offset: all of one kind on the stack.
    private static ImmutableArray<(CliTypeIdentity Type, int Offset)> Reads(int length) => length switch
    {
        0 => [],
        1 => [(Byte, 0)],
        2 => [(UInt16, 0)],
        3 => [(UInt16, 0), (Byte, 2)],
        4 => [(Int32, 0)],
        < 8 => [(Int32, 0), (Int32, length - 4)],
        8 => [(Int64, 0)],
        <= 16 => [(Int64, 0), (Int64, length - 8)],
        <= 24 => [(Int64, 0), (Int64, 8), (Int64, length - 8)],
        _ => [(Int64, 0), (Int64, 8), (Int64, 16), (Int64, length - 8)],
    };
}
