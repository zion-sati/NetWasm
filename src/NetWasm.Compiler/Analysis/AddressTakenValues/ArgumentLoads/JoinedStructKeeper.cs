// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

// `Take(a ? first : second)` leaves the chosen struct on the stack where the two ways meet, which is one in memory, and so are the two. In a
// local, it splits with them.
internal sealed class JoinedStructKeeper(INonFallthroughEntryFinder entries, IStructLocalJoinFinder joins, IPassedStructReader structs) : IJoinedStructKeeper
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStructLocalJoinFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IPassedStructReader _structs = structs ?? throw new ArgumentNullException(nameof(structs));

    public CilMethodBody Keep(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Body.Instructions;
        var entered = _entries.Find(body.Body);
        List<(int Join, CliTypeIdentity Type)>? kept = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            // A store is what the struct needs, and a branch only takes it further.
            if (instructions[index].Operation is CilOperation.StoreLocal or CilOperation.Branch || !entered.Contains(instructions[index].Offset) ||
                !body.Validated.InstructionEntryStacks.TryGetValue(instructions[index].Offset, out var stack) || stack is not [.., CliValueKind.ValueType])
            {
                continue;
            }
            if (Joined(body.Body, index) is { } type) (kept ??= []).Add((index, type));
        }
        return kept is null ? body.Body : WithLocals(body.Body, kept);
    }

    // The type of the struct that every way into the instruction loads whole just before, or null.
    private CliTypeIdentity? Joined(CilMethodBody body, int join)
    {
        CliTypeIdentity? type = null;
        return _joins.Find(body.Instructions, join, load => _structs.Read(body, body.Instructions[load]) is { } loaded && (type ??= loaded).Equals(loaded)) is null
            ? null
            : type;
    }

    private static CilMethodBody WithLocals(CilMethodBody body, List<(int Join, CliTypeIdentity Type)> kept)
    {
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        for (var index = 0; index < kept.Count; index++)
        {
            var local = new CilOperand.Index(body.Locals.Length + index);
            replacements[kept[index].Join].InsertRange(0, [new(0, 0, CilOperation.StoreLocal, local), new(0, 0, CilOperation.LoadLocal, local)]);
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.AddRange(kept.Select(static join => join.Type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(kept.Select(static join => join.Type)),
        };
    }
}
