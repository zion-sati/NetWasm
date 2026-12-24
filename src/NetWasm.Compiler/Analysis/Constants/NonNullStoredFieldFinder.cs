// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface INonNullStoredFieldFinder
{
    // Of the candidates, those every store the program makes fills with a reference that is not null.
    ImmutableHashSet<EntityKey> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, FieldDefinitionModel> candidates);
}

// A store of a candidate in a body that can run (one the validator gave a stack) must be one the value flow recorded
// (INonNullValueFlow; one it recorded nothing for may store anything), storing a reference that needs only calls that
// return no null (INonNullReturnFinder) and other candidates. The fields kept are the greatest set whose stores need only
// fields in the set: a field lost takes every field whose stores need it along. A method returning such a field is not
// taken to return no null: the calls a store needs are found first, alone.
//
// Cost: the value flow of each body that stores a candidate, on all cores; the removals linear in the fields and needs.
internal sealed class NonNullStoredFieldFinder(INonNullValueFlow flow, INonNullReturnFinder returns) : INonNullStoredFieldFinder
{
    private readonly INonNullValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly INonNullReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));

    public ImmutableHashSet<EntityKey> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, FieldDefinitionModel> candidates)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(candidates);
        var sites = program.DispatchCallSites;
        var storing = bodies.Where(body => Stores(body).Any()).ToArray();
        // Solving a body reads only the body, so the bodies are solved on all cores.
        var stores = OrderedParallel.Map(storing.Length, position => _flow.Solve(storing[position], sites).FieldStores);
        var methods = _returns.Find(bodies, sites).Methods;
        var names = candidates.Keys.ToDictionary(NonNullFlow.FieldNeed, static key => key, StringComparer.Ordinal);
        var needs = candidates.Keys.ToDictionary(static key => key, static _ => new HashSet<string>(StringComparer.Ordinal));
        var kept = candidates.Keys.ToHashSet();
        for (var position = 0; position < storing.Length; position++)
        {
            // A store the flow recorded nothing for may store anything.
            var recorded = stores[position].Select(static store => store.Offset).ToHashSet();
            foreach (var (offset, field) in Stores(storing[position]))
            {
                if (!recorded.Contains(offset)) kept.Remove(field);
            }
            foreach (var store in stores[position])
            {
                if (!kept.Contains(store.Field)) continue;
                if (store.Needs is null || store.Needs.Any(need => !methods.Contains(need) && !names.ContainsKey(need)))
                {
                    kept.Remove(store.Field);
                    continue;
                }
                needs[store.Field].UnionWith(store.Needs.Where(names.ContainsKey));
            }
        }
        // A field needing a field that is not kept is not kept either: the removals run through who needs whom once.
        var needing = new Dictionary<EntityKey, List<EntityKey>>();
        foreach (var (field, needed) in needs)
        {
            foreach (var name in needed)
            {
                var other = names[name];
                if (!needing.TryGetValue(other, out var list)) needing[other] = list = [];
                list.Add(field);
            }
        }
        var removed = new Queue<EntityKey>(candidates.Keys.Where(field => !kept.Contains(field)));
        while (removed.TryDequeue(out var field))
        {
            foreach (var dependent in needing.GetValueOrDefault(field) ?? []) if (kept.Remove(dependent)) removed.Enqueue(dependent);
        }
        return [.. kept];

        // The candidate stores of the body that can run (that the validator gave a stack), by offset.
        IEnumerable<(int Offset, EntityKey Field)> Stores(ManagedMethodBody body)
        {
            var stacks = body.ControlFlow.InstructionEntryStacks;
            return body.ControlFlow.Graph.MethodBody.Instructions
                .Where(instruction => instruction.Operation is CilOperation.StoreField or CilOperation.StoreStaticField &&
                    stacks.ContainsKey(instruction.Offset))
                .Select(static instruction => (instruction.Offset, Field: CilOperands.FieldKey(instruction.Operand)))
                .Where(store => candidates.ContainsKey(store.Field));
        }
    }
}
