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
    // definitions each load of the arguments given reads. An argument whose address the body takes is not followed.
    KnownValueBody Analyze(CilMethodBody body, IEnumerable<int> arguments);
}

// A body with what reading its values takes. A load of a followed argument reads the definitions DefinitionsOf gives:
// ReachingStores.Entry for the argument's value on entry, or the offset of a starg. A load of an argument not followed,
// or of one stored in a body too large to follow store by store, reads none.
internal sealed class KnownValueBody(
    CilMethodBody body,
    ValidatedControlFlowGraph validated,
    StackSlotOrigins origins,
    IReadOnlyDictionary<int, ImmutableArray<int>> argumentDefinitions)
{
    internal CilMethodBody Body { get; } = body ?? throw new ArgumentNullException(nameof(body));

    internal ValidatedControlFlowGraph Validated { get; } = validated ?? throw new ArgumentNullException(nameof(validated));

    internal StackSlotOrigins Origins { get; } = origins ?? throw new ArgumentNullException(nameof(origins));

    // The values KnownArgumentValueReader found for the body's argument stores, by offset: each store is read once, and
    // one being read has none.
    internal Dictionary<int, KnownValue?> StoredValues { get; } = [];

    private readonly IReadOnlyDictionary<int, ImmutableArray<int>> _argumentDefinitions =
        argumentDefinitions ?? throw new ArgumentNullException(nameof(argumentDefinitions));

    // The definitions the load at the index reads.
    internal ImmutableArray<int> DefinitionsOf(int load) =>
        _argumentDefinitions.TryGetValue(Body.Instructions[load].Offset, out var definitions) ? definitions : [];

    // Whether the load at the index reads the argument's value on entry and no store's.
    internal bool ReadsEntryValue(int load) => DefinitionsOf(load) is [ReachingStores.Entry];
}

// The stores of an argument the body writes are followed by reaching definitions (ReachingStores over arguments), so each
// load reads the caller's value or the stores that reach it; an argument the body never writes reads the caller's value
// at every load, with no flow to run.
internal sealed class KnownValueBodyAnalyzer(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IReachingStores argumentStores) : IKnownValueBodyAnalyzer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IReachingStores _argumentStores = argumentStores ?? throw new ArgumentNullException(nameof(argumentStores));

    public KnownValueBody Analyze(CilMethodBody body, IEnumerable<int> arguments)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(arguments);
        var validated = _stacks.Validate(_graphs.Build(body));
        var producers = _origins.Analyze(validated);
        var followed = arguments.ToHashSet();
        HashSet<int> stored = [];
        HashSet<int> addressed = [];
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is not CilOperand.Index { Value: var argument } || !followed.Contains(argument))
            {
                continue;
            }
            if (instruction.Operation == CilOperation.StoreArgument)
            {
                stored.Add(argument);
            }
            else if (instruction.Operation == CilOperation.LoadArgumentAddress)
            {
                addressed.Add(argument);
            }
        }
        followed.ExceptWith(addressed);
        stored.IntersectWith(followed);
        var definitions = new Dictionary<int, ImmutableArray<int>>();
        if (stored.Count != 0 && _argumentStores.Resolve(validated.Graph, stored) is { } reaching)
        {
            foreach (var (load, reached) in reaching)
            {
                definitions.Add(load, reached);
            }
        }
        foreach (var instruction in body.Instructions)
        {
            if (instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } &&
                followed.Contains(argument) && !stored.Contains(argument))
            {
                definitions.Add(instruction.Offset, [ReachingStores.Entry]);
            }
        }
        return new(body, validated, producers, definitions);
    }
}
