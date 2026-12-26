// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownValueBodyAnalyzer
{
    // The body read for the values its instructions push: its typed stacks, the producer of each stack value, and the
    // definitions each load of the slots given reads. A slot whose address the body takes is not followed.
    KnownValueBody Analyze(CilMethodBody body, IEnumerable<int> slots);
}

// A body with what reading its values takes. A load of a followed argument or local reads the definitions DefinitionsOf
// gives: ReachingStores.Entry for an argument's value on entry, or the offset of a store. A load of one not followed, or
// of one stored in a body too large to follow store by store, reads none.
internal sealed class KnownValueBody(
    CilMethodBody body,
    ValidatedControlFlowGraph validated,
    StackSlotOrigins origins,
    IReadOnlyDictionary<int, ImmutableArray<int>> definitions)
{
    internal CilMethodBody Body { get; } = body ?? throw new ArgumentNullException(nameof(body));

    internal ValidatedControlFlowGraph Validated { get; } = validated ?? throw new ArgumentNullException(nameof(validated));

    internal StackSlotOrigins Origins { get; } = origins ?? throw new ArgumentNullException(nameof(origins));

    // The values KnownArgumentValueReader found for the body's stores, by offset: each store is read once, and
    // one being read has none.
    internal Dictionary<int, KnownValue?> StoredValues { get; } = [];

    private readonly IReadOnlyDictionary<int, ImmutableArray<int>> _definitions =
        definitions ?? throw new ArgumentNullException(nameof(definitions));

    // The definitions the load at the index reads.
    internal ImmutableArray<int> DefinitionsOf(int load) =>
        _definitions.TryGetValue(Body.Instructions[load].Offset, out var definitions) ? definitions : [];

    // Whether the load at the index reads the argument's value on entry and no store's.
    internal bool ReadsEntryValue(int load) => DefinitionsOf(load) is [ReachingStores.Entry];
}

// Follows the arguments, or the locals, as `kind` says. The stores of a slot the body writes are followed by reaching
// definitions (ReachingStores over the same kind), so each load reads the caller's value or the stores that reach it; an
// argument the body never writes reads the caller's value at every load, with no flow to run.
internal sealed class KnownValueBodyAnalyzer(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IReachingStores reachingStores,
    StoredSlots kind) : IKnownValueBodyAnalyzer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IReachingStores _reachingStores = reachingStores ?? throw new ArgumentNullException(nameof(reachingStores));
    private readonly StoredSlots _kind = kind ?? throw new ArgumentNullException(nameof(kind));

    public KnownValueBody Analyze(CilMethodBody body, IEnumerable<int> slots)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(slots);
        var validated = _stacks.Validate(_graphs.Build(body));
        var producers = _origins.Analyze(validated);
        var followed = slots.ToHashSet();
        HashSet<int> stored = [];
        HashSet<int> addressed = [];
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is not CilOperand.Index { Value: var slot } || !followed.Contains(slot))
            {
                continue;
            }
            if (instruction.Operation == _kind.Store)
            {
                stored.Add(slot);
            }
            else if (instruction.Operation == _kind.Address)
            {
                addressed.Add(slot);
            }
        }
        followed.ExceptWith(addressed);
        stored.IntersectWith(followed);
        var definitions = new Dictionary<int, ImmutableArray<int>>();
        if (stored.Count != 0 && _reachingStores.Resolve(validated.Graph, stored) is { } reaching)
        {
            foreach (var (load, reached) in reaching)
            {
                definitions.Add(load, reached);
            }
        }
        foreach (var instruction in body.Instructions)
        {
            if (_kind.EnteredWithValue && instruction.Operation == _kind.Load &&
                instruction.Operand is CilOperand.Index { Value: var slot } && followed.Contains(slot) && !stored.Contains(slot))
            {
                definitions.Add(instruction.Offset, [ReachingStores.Entry]);
            }
        }
        return new(body, validated, producers, definitions);
    }
}
