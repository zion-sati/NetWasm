// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

// Walks a block's instructions with the stack of the local addresses they leave: a direct call and a field access
// judge the addresses they take, and any other instruction lets them escape.
internal sealed class BlockOriginTracker(
    IDirectCallEffectApplier calls,
    IFieldOriginApplier fields,
    IUnmodeledInstructionApplier others) : IBlockOriginTracker
{
    private readonly IDirectCallEffectApplier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IFieldOriginApplier _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IUnmodeledInstructionApplier _others = others ?? throw new ArgumentNullException(nameof(others));

    public void Track(AddressOriginScan scan, AddressTakenPromotionRequest request, StructuredBlockDefinition block)
    {
        var method = request.Method;
        var instructions = block.Instructions
            .Where(instruction => method.InstructionEntryStacks.ContainsKey(instruction.Offset))
            .ToImmutableArray();
        if (instructions.IsEmpty)
        {
            return;
        }

        var origins = Enumerable.Repeat(ImmutableHashSet<int>.Empty,
            method.InstructionEntryStacks[instructions[0].Offset].Length).ToList();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            var entryCount = method.InstructionEntryStacks[instruction.Offset].Length;
            if (origins.Count != entryCount)
            {
                foreach (var origin in origins) scan.Rejected.UnionWith(origin);
                origins = [.. Enumerable.Repeat(ImmutableHashSet<int>.Empty, entryCount)];
            }

            if (instruction.Operation == CilOperation.LoadLocalAddress)
            {
                var local = CilOperandReader.GetIndex(instruction);
                origins.Add(scan.Promoted.ContainsKey(local) ? [local] : []);
                continue;
            }

            if (instruction.Operation == CilOperation.Duplicate)
            {
                origins.Add(origins[^1]);
                continue;
            }

            if (_fields.Apply(scan, instruction, origins))
            {
                continue;
            }

            if (instruction.Operation == CilOperation.Call)
            {
                if (!_calls.Apply(scan, request, instruction, origins))
                {
                    foreach (var origin in origins) scan.Rejected.UnionWith(origin);
                    origins.Clear();
                }
                continue;
            }

            _others.Apply(method, instructions, index, origins, scan.Rejected.UnionWith);
        }

        foreach (var origin in origins) scan.Rejected.UnionWith(origin);
    }
}
