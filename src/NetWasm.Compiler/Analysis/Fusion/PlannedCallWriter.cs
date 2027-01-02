// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The plan proved that each call's object is a new one of the exact type, so a virtual call on it reaches that method and
// its null check never fails. A call on anything else keeps its check (ObjectCall.ChecksReceiver). A body without planned
// constructions keeps its numbering.
internal sealed class PlannedCallWriter(IConstructionExpander constructions) : IPlannedCallWriter
{
    private readonly IConstructionExpander _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public DirectCalls Write(CilMethodBody body, ImmutableArray<ObjectCall> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        foreach (var call in calls.Where(static call => !call.Constructs))
        {
            instructions[call.Call] = instructions[call.Call] with
            {
                Operation = call.Operation,
                Operand = new CilOperand.MethodInstance(call.Method),
            };
        }
        var direct = body with { Instructions = instructions.ToImmutable() };
        return calls.Any(static call => call.Constructs)
            ? Expanded(direct, calls)
            : new(direct, [.. calls.Select(call => direct.Instructions[call.Call].Offset)]);
    }

    private DirectCalls Expanded(CilMethodBody body, ImmutableArray<ObjectCall> calls)
    {
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var places = calls.ToDictionary(static call => call.Call, static _ => 0);
        var added = new List<CliTypeIdentity>();
        foreach (var call in calls.Where(static call => call.Constructs))
        {
            var expanded = _constructions.Expand(body.Instructions[call.Call], call.Method, body.Locals.Length + added.Count);
            (replacements[call.Call], places[call.Call]) = (expanded.Instructions, expanded.Call);
            added.AddRange(expanded.Locals);
        }
        // Splice numbers the instructions from 0, one apart.
        var offsets = ImmutableHashSet.CreateBuilder<int>();
        for (int index = 0, start = 0; index < replacements.Length; start += replacements[index++].Count)
        {
            if (places.TryGetValue(index, out var place)) offsets.Add(start + place);
        }
        return new(RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = [.. body.Locals, .. added.Select(static type => type.StackKind)],
            LocalSignatureTypes = [.. body.LocalSignatureTypes, .. added],
            // A constructor's call takes the object beside the arguments that the newobj took.
            MaxStack = body.MaxStack + 1,
        }, offsets.ToImmutable());
    }
}
