// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// cpblk copies a block through chunks chosen by its length, the last of which may overlap the one before it. Where the length
// is a known 2, 4 or 8 bytes, as in Number.WriteTwoDigits and WriteFourDigits, those are the same bytes read and written
// twice. One value of that size, read and then written unaligned, copies them once. An unaligned access checks nothing, as
// cpblk doesn't. A volatile copy stays one access of the kind the program asked for.
internal sealed class KnownLengthBlockCopyRewriter(
    IControlFlowGraphBuilder graphs, IKnownLengthAnalyzer lengths, IReplacedInstructionSplicer splicer) : IMethodRewriteRule
{
    private static readonly CliTypeIdentity UInt16 = CliTypeIdentity.Primitive("u2", CliValueKind.I4);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IKnownLengthAnalyzer _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));
    private readonly IReplacedInstructionSplicer _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.CopyBlock)) return body;
        var known = _lengths.Analyze(body, _graphs.Build(body));
        Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>>? replaced = null;
        // Its three operands are pushed before it.
        for (var copy = 1; copy < instructions.Length; copy++)
        {
            if (instructions[copy].Operation != CilOperation.CopyBlock) continue;
            var prefix = instructions[copy - 1].Operation;
            // The operands are on the stack from the copy's prefix on.
            var start = prefix == CilOperation.Unaligned ? copy - 1 : copy;
            if (prefix == CilOperation.Volatile || ValueOf(known.OnTopAt(start)) is not { } type) continue;
            replaced ??= [];
            replaced[start] = [];
            replaced[copy] = OneAccess(type);
        }
        return replaced is null ? body : _splicer.Splice(body, replaced);
    }

    private static CliTypeIdentity? ValueOf(long? length) => length switch
    {
        2 => UInt16,
        4 => Int32,
        8 => Int64,
        _ => null,
    };

    // destination, source, length: the source's value is loaded over the length and the source.
    private static ImmutableArray<(CilOperation, CilOperand)> OneAccess(CliTypeIdentity type) =>
    [
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.Unaligned, new CilOperand.Index(1)),
        (CilOperation.LoadObject, new CilOperand.TypeIdentity(type)),
        (CilOperation.Unaligned, new CilOperand.Index(1)),
        (CilOperation.StoreObject, new CilOperand.TypeIdentity(type)),
    ];
}
