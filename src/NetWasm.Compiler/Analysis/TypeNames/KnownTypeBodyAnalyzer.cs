// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// A known type's Type object keeps its type through the copies dup makes of it and through a local, where one store is all
// a load of the local can read. `locals` says where a load may read the null the local starts with.
internal sealed class KnownTypeBodyAnalyzer(
    IKnownTypeObjectReader types,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IReachingStores locals) : IKnownTypeBodyAnalyzer
{
    private readonly IKnownTypeObjectReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IReachingStores _locals = locals ?? throw new ArgumentNullException(nameof(locals));

    public KnownTypeBody? Analyze(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var known = new Dictionary<int, CliTypeIdentity>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (_types.Read(instructions[index]) is { } type) known.Add(index, type);
        }
        if (known.Count == 0) return null;
        var validated = _stacks.Validate(_graphs.Build(body));
        var origins = _origins.Analyze(validated);
        Follow(Sources(validated, origins), known);
        return new(validated, origins, known);
    }

    // Gives every copy the type of what it copies, from the values made outward, so each copy is looked at once.
    private static void Follow(ILookup<int, int> copies, Dictionary<int, CliTypeIdentity> known)
    {
        var pending = new Queue<int>(known.Keys.Order());
        while (pending.TryDequeue(out var source))
        {
            foreach (var copy in copies[source])
            {
                if (known.TryAdd(copy, known[source])) pending.Enqueue(copy);
            }
        }
    }

    // The instructions that push a copy of one value, by the instruction that pushed that value.
    private ILookup<int, int> Sources(ValidatedControlFlowGraph validated, StackSlotOrigins origins)
    {
        var instructions = validated.Graph.MethodBody.Instructions;
        var stored = instructions.Where(static instruction => instruction.Operation == CilOperation.StoreLocal)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value).ToHashSet();
        var stores = stored.Count == 0 ? null : _locals.Resolve(validated.Graph, stored);
        var indexes = instructions.Select(static (instruction, index) => (instruction.Offset, index))
            .ToDictionary(static entry => entry.Offset, static entry => entry.index);
        var copies = new List<(int Source, int Copy)>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            var reader = instruction.Operation switch
            {
                CilOperation.Duplicate => instruction,
                CilOperation.LoadLocal when stores is not null && stores.TryGetValue(instruction.Offset, out var reaching) &&
                    reaching is [var only] && only != ReachingStores.Entry => instructions[indexes[only]],
                _ => null,
            };
            if (reader is not null && validated.InstructionEntryStacks.TryGetValue(reader.Offset, out var stack) &&
                origins.Producer(reader.Offset, stack.Length - 1) is { } source)
            {
                copies.Add((source, index));
            }
        }
        return copies.ToLookup(static copy => copy.Source, static copy => copy.Copy);
    }
}
