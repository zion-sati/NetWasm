// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// An object whose field is stored to is loaded before the value is made, and waits under it across the value's branches:
// `Current = list[index]`, once the indexer's range check is in the body. It is loaded right before the store instead, and
// the value is kept in a local of its own meanwhile, so object replacement can follow the object. No store to the object's
// local runs while it waits, and nobody has the local's address, so what waits is what the local still holds.
internal sealed class StackHeldReceiverRewriter(
    INonFallthroughEntryFinder entries,
    IStackValueConsumerFinder consumers,
    ILocalUseReader uses,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    IAccessedFieldReader fields) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.StoreField)) return body;
        var entered = _entries.Find(body);
        var waiting = _uses.Read(body)
            .Where(pair => body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value.Addresses.IsEmpty)
            .SelectMany(static pair => pair.Value.Loads.Select(load => (Load: load, pair.Value.Stores)))
            .Where(local => _consumers.Find(instructions, entered, local.Load) is null)
            .OrderBy(static local => local.Load)
            .ToArray();
        if (waiting.Length == 0) return body;
        var validated = _stacks.Validate(_graphs.Build(body));
        var origins = _origins.Analyze(validated);
        var values = new List<(CliValueKind Kind, CliTypeIdentity Type)>();
        List<CilInstruction>[]? replacements = null;
        foreach (var (load, stores) in waiting)
        {
            if (origins.ConsumersOf(load) is not { Count: 1 } taken) continue;
            var taker = taken.Single();
            var receives = instructions[taker].Operation == CilOperation.StoreField && origins.Producers[taker][^2] == load;
            if (!receives || stores.Any(store => origins.Producers[store].Contains(load))) continue;
            var value = new CilOperand.Index(body.Locals.Length + values.Count);
            values.Add((validated.InstructionEntryStacks[instructions[taker].Offset][^1], _fields.Read(instructions[taker]).Type));
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[load].Clear();
            replacements[taker].InsertRange(0,
            [
                instructions[load] with { Operation = CilOperation.StoreLocal, Operand = value },
                instructions[load],
                instructions[load] with { Operation = CilOperation.LoadLocal, Operand = value },
            ]);
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                Locals = body.Locals.AddRange(values.Select(static value => value.Kind)),
                LocalSignatureTypes = body.LocalSignatureTypes.AddRange(values.Select(static value => value.Type)),
            };
    }
}
