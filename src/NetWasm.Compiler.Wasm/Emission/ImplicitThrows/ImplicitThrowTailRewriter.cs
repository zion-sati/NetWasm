// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

// A body whose throws branch to one block per exception kind, and the sites of its calls in body order.
internal readonly record struct FoldedBody(byte[] Body, ImmutableArray<long> CallSites);

// Gives a body one block per exception kind its throws make, around all of its code, outermost first in kind order:
//
//   block ... block <code> return end call <kind's throw function> unreachable ... end call ... unreachable end
//
// Each throw `if; <tag>; call managed.throw; unreachable; end` becomes `br_if` to its kind's block, whose end calls the
// kind's throw function: the condition the if took is the one br_if takes, and nothing runs between the check and the
// throw either way. The body's code ends in `return`, which takes what its last end left. A branch that named the
// function's own block names it past the new blocks.
internal static class ImplicitThrowTailRewriter
{
    private const byte Unreachable = 0x00;
    private const byte Block = 0x02;
    private const byte End = 0x0B;
    private const byte BranchIf = 0x0D;
    private const byte Return = 0x0F;
    private const byte Call = 0x10;
    private const byte EmptyBlockType = 0x40;

    public static FoldedBody Rewrite(
        byte[] body,
        ImplicitThrowTailScan scan,
        IReadOnlyDictionary<ManagedExceptionKind, int> throwFunctions,
        ImmutableArray<long> callSites)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(throwFunctions);
        var kinds = scan.Tails.Select(static tail => tail.Kind).Distinct().Order().ToArray();
        var blocks = kinds.Length;
        var output = new ArrayBufferWriter<byte>(body.Length + 4 * blocks + 8);
        output.Write(body.AsSpan(0, scan.CodeStart));
        for (var block = 0; block < blocks; block++) output.Write([Block, EmptyBlockType]);

        var copied = scan.CodeStart;
        var tail = 0;
        var label = 0;
        while (tail < scan.Tails.Length || label < scan.Labels.Length)
        {
            if (label == scan.Labels.Length || tail < scan.Tails.Length && scan.Tails[tail].Start < scan.Labels[label].Start)
            {
                var next = scan.Tails[tail++];
                output.Write(body.AsSpan(copied, next.Start - copied));
                output.Write([BranchIf]);
                // The innermost block is the last kind's, at the depth of the blocks open around the throw.
                Unsigned(output, (uint)(next.Depth + blocks - 1 - Array.IndexOf(kinds, next.Kind)));
                copied = next.End;
            }
            else
            {
                var next = scan.Labels[label++];
                output.Write(body.AsSpan(copied, next.Start - copied));
                Unsigned(output, next.NamesFunction ? next.Value + (uint)blocks : next.Value);
                copied = next.End;
            }
        }
        output.Write(body.AsSpan(copied, scan.LastEnd - copied));
        output.Write([Return]);
        for (var block = blocks - 1; block >= 0; block--)
        {
            output.Write([End, Call]);
            Unsigned(output, (uint)throwFunctions[kinds[block]]);
            output.Write([Unreachable]);
        }
        output.Write([End]);
        return new(output.WrittenSpan.ToArray(), Sites(callSites, scan.Tails, blocks));
    }

    // The sites less those of the folded calls, then none for each block's call, which come last in the body.
    private static ImmutableArray<long> Sites(ImmutableArray<long> callSites, ImmutableArray<ImplicitThrowTail> tails,
        int blocks)
    {
        if (callSites.IsEmpty) return callSites;
        var folded = tails.Select(static tail => tail.Call).ToHashSet();
        return [.. callSites.Where((_, call) => !folded.Contains(call)), .. Enumerable.Repeat(0L, blocks)];
    }

    private static void Unsigned(ArrayBufferWriter<byte> output, uint value)
    {
        do
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            if (value != 0) current |= 0x80;
            output.Write([current]);
        }
        while (value != 0);
    }
}
