// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Where paths join with a reference that is stored and tested for null, a path that brings null stores it itself and goes
// where the test would have sent it:
//   ldnull; br J        J: stloc x; ldloc x; brfalse T        the path stores null in x and branches to T.
// Every branch goes forward, so none enters a loop at a second place. Where the test is the first code of a protected block, the
// path falls into the block as before.
internal sealed class StoredNullThreader(IBranchEntryCounter entries, ISharedRegionDecider regions) : IMethodRewriteRule
{
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ISharedRegionDecider _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var code = body.Instructions;
        if (!code.Any(static instruction => instruction.Operation == CilOperation.LoadNull)) return body;
        var entered = _entries.Count(body);
        List<CilInstruction>[]? replacements = null;
        for (var way = 1; way < code.Length; way++)
        {
            if (code[way] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var offset } } || offset <= code[way].Offset ||
                entered.ContainsKey(code[way].Offset) || !BringsNull(way) || Destination(code.BinarySearch(code[0] with { Offset = offset }, ByOffset)) is not var (store, destination))
            {
                continue;
            }
            replacements ??= [.. code.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[way] = [store, code[way] with { Operand = new CilOperand.BranchTarget(destination) }];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        // ldnull before the branch, or before a local it only passes through.
        bool BringsNull(int way)
        {
            if (way >= 3 && code[way - 1].Operation == CilOperation.LoadLocal && code[way - 2].Operation == CilOperation.StoreLocal &&
                Equals(code[way - 1].Operand, code[way - 2].Operand) && !entered.ContainsKey(code[way - 1].Offset) && !entered.ContainsKey(code[way - 2].Offset))
            {
                way -= 2;
            }
            return code[way - 1].Operation == CilOperation.LoadNull;
        }

        // The store at the join, and where its test sends null.
        (CilInstruction Store, int Destination)? Destination(int join)
        {
            if (join + 2 >= code.Length || code[join].Operation != CilOperation.StoreLocal || code[join + 1].Operation != CilOperation.LoadLocal ||
                !Equals(code[join].Operand, code[join + 1].Operand) || code[join + 2].Operand is not CilOperand.BranchTarget { Offset: var target })
            {
                return null;
            }
            var destination = code[join + 2].Operation switch
            {
                CilOperation.BranchIfFalse => target,
                CilOperation.BranchIfTrue => code[join + 2].NextOffset,
                _ => -1,
            };
            // A protected block is entered only by falling into it, and the store may stand before one that the test is in.
            return destination > code[join].Offset && _regions.Share(body, code[join].Offset, destination) ? (code[join], destination) : null;
        }
    }

    private static readonly Comparer<CilInstruction> ByOffset = Comparer<CilInstruction>.Create(static (one, other) => one.Offset.CompareTo(other.Offset));
}
