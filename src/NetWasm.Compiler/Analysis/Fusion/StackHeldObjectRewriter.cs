// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A new object that waits on the stack across branches is loaded right before what takes it instead, and the values above it
// there are kept in locals of their own meanwhile, so object replacement can follow the object. Its field's store has it
// under the value: `Current = list[index]`, once the indexer's range check is in the body. A call has it under the arguments
// after it: `numbers.Any(x => x > 3)` makes the delegate, if it was not before, with the numbers on the stack. No store to
// the object's local runs while it waits, and nobody has the local's address, so what waits is what the local still holds.
internal sealed class StackHeldObjectRewriter(
    INonFallthroughEntryFinder entries,
    IStackHoldReader holds,
    IReplaceableConstructionReader constructions,
    ILocalUseReader uses,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    IHeldObjectTakerReader takers) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStackHoldReader _holds = holds ?? throw new ArgumentNullException(nameof(holds));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IHeldObjectTakerReader _takers = takers ?? throw new ArgumentNullException(nameof(takers));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var entered = _entries.Find(body);
        var waiting = _uses.Read(body)
            .Where(pair => body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value.Addresses.IsEmpty &&
                pair.Value.Stores.Any(store => _constructions.Read(instructions[store - 1]) is not null))
            .SelectMany(static pair => pair.Value.Loads.Select(load => (Load: load, pair.Value.Stores)))
            .Where(local => _holds.OutlivesBlock(instructions, entered, local.Load))
            .OrderBy(static local => local.Load)
            .ToArray();
        if (waiting.Length == 0) return body;
        var validated = _stacks.Validate(_graphs.Build(body));
        var origins = _origins.Analyze(validated);
        var types = new List<CliTypeIdentity>();
        List<CilInstruction>[]? replacements = null;
        foreach (var (load, stores) in waiting)
        {
            if (origins.ConsumersOf(load) is not { Count: 1 } taken) continue;
            var taker = taken.Single();
            // A value that its local's type would convert stays where it is.
            if (_takers.Read(instructions, taker, origins.Producers[taker], load) is not { } above ||
                !validated.InstructionEntryStacks[instructions[taker].Offset].TakeLast(above.Length)
                    .SequenceEqual(above.Select(static type => type.StackKind)) ||
                stores.Any(store => origins.Producers[store].Contains(load)))
            {
                continue;
            }
            var kept = Enumerable.Range(body.Locals.Length + types.Count, above.Length).ToArray();
            types.AddRange(above);
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[load].Clear();
            replacements[taker].InsertRange(0,
            [
                .. kept.Reverse().Select(local => Access(CilOperation.StoreLocal, local)),
                instructions[load],
                .. kept.Select(local => Access(CilOperation.LoadLocal, local)),
            ]);

            CilInstruction Access(CilOperation operation, int local) =>
                instructions[load] with { Operation = operation, Operand = new CilOperand.Index(local) };
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                Locals = body.Locals.AddRange(types.Select(static type => type.StackKind)),
                LocalSignatureTypes = body.LocalSignatureTypes.AddRange(types),
            };
    }
}
