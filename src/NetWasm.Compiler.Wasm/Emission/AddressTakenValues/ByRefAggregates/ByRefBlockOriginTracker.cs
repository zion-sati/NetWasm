// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

// Walks a block's instructions with the stack of the parameter addresses they leave. A parameter that is assigned,
// has its own address taken, or may be reached by a call that is not pure or by another store cannot be promoted.
internal sealed class ByRefBlockOriginTracker(
    IByRefFieldOriginApplier fields,
    IByRefObjectOriginApplier objects,
    IByRefCallPurityDecider purity,
    IByRefMemoryChangeDecider changes,
    IUnmodeledInstructionApplier others) : IByRefBlockOriginTracker
{
    private readonly IByRefFieldOriginApplier _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IByRefObjectOriginApplier _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IByRefCallPurityDecider _purity = purity ?? throw new ArgumentNullException(nameof(purity));
    private readonly IByRefMemoryChangeDecider _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly IUnmodeledInstructionApplier _others = others ?? throw new ArgumentNullException(nameof(others));

    public void Track(ByRefOriginScan scan, ManagedByRefAggregatePromotionRequest request, StructuredBlockDefinition block)
    {
        var method = request.Method;
        var instructions = block.Instructions
            .Where(instruction => method.InstructionEntryStacks.ContainsKey(instruction.Offset))
            .ToImmutableArray();
        if (instructions.IsEmpty)
        {
            return;
        }

        var origins = Enumerable.Repeat(ImmutableHashSet<ByRefOrigin>.Empty,
            method.InstructionEntryStacks[instructions[0].Offset].Length).ToList();
        Action<ImmutableHashSet<ByRefOrigin>> escape =
            set => scan.Rejected.UnionWith(set.Select(origin => origin.ParameterIndex));
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            var entryCount = method.InstructionEntryStacks[instruction.Offset].Length;
            if (origins.Count != entryCount)
            {
                origins.ForEach(escape);
                origins = [.. Enumerable.Repeat(ImmutableHashSet<ByRefOrigin>.Empty, entryCount)];
            }

            if (instruction.Operation == CilOperation.LoadArgument)
            {
                var parameter = CilOperandReader.GetIndex(instruction);
                origins.Add(scan.Candidates.ContainsKey(parameter) ? [new(parameter, null)] : []);
                continue;
            }

            if (instruction.Operation == CilOperation.Duplicate)
            {
                origins.Add(origins[^1]);
                continue;
            }

            var accessed = _fields.Apply(scan, instruction, origins) ||
                _objects.Apply(scan, method.Header, instruction, origins);
            // A store that is a parameter's projection writes its lane too; any other may write the lane's memory alone.
            if (!scan.Projections.ContainsKey(instruction.Offset) && _changes.Decide(instruction))
            {
                scan.Rejected.UnionWith(scan.Candidates.Keys);
            }
            if (accessed)
            {
                continue;
            }

            if (instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress)
            {
                var parameter = CilOperandReader.GetIndex(instruction);
                if (scan.Candidates.ContainsKey(parameter))
                {
                    scan.Rejected.Add(parameter);
                }
            }
            else if (instruction.Operation is CilOperation.CallVirtual or CilOperation.CallIndirect or CilOperation.NewObject ||
                instruction.Operation == CilOperation.Call && !_purity.Decide(request, instruction))
            {
                scan.Rejected.UnionWith(scan.Candidates.Keys);
            }

            _others.Apply(method, instructions, index, origins, escape);
        }

        origins.ForEach(escape);
    }
}
