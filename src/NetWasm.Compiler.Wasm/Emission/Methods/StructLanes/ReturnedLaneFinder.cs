// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// Where the method returns the value in results, each returned local of that shape lives in the return shape's scratch
// locals (lanes): its address pushes push nothing, its field stores and loads use the lanes, its initobj clears them, and
// the ret returns them. Each returning block is taken alone: its local is referenced only there. The local kept in the
// caller's buffer instead is ReturnBufferLocalFinder's.
internal sealed class ReturnedLaneFinder(IReturnedLaneAccessPlanner accesses) : IReturnedLaneFinder
{
    private readonly IReturnedLaneAccessPlanner _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));

    public ReturnLanePlan? Find(StructuredMethod method, StructResultShape shape,
        IReadOnlyDictionary<int, LocalReferences> references, IReadOnlySet<int> captured)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(captured);
        // The method returns a value type: the shape is its return type's.
        var locals = ImmutableHashSet.CreateBuilder<int>();
        var wholeLoads = ImmutableHashSet.CreateBuilder<int>();
        var returns = ImmutableHashSet.CreateBuilder<int>();
        var addresses = ImmutableHashSet.CreateBuilder<int>();
        var stores = ImmutableDictionary.CreateBuilder<int, int>();
        var loads = ImmutableDictionary.CreateBuilder<int, int>();
        var clears = ImmutableHashSet.CreateBuilder<int>();
        foreach (var home in method.Blocks.Values)
        {
            if (home.Exit is not StructuredTerminalExit { Instruction: { Operation: CilOperation.Return } ret } ||
                home.Instructions is not [.., { Operation: CilOperation.LoadLocal } load] ||
                !method.InstructionEntryStacks.TryGetValue(ret.Offset, out var stack) || stack is not [CliValueKind.ValueType])
            {
                continue;
            }
            var local = CilOperandReader.GetIndex(load);
            if (method.Header.LocalSignatureTypes[local].StackKind != CliValueKind.ValueType || captured.Contains(local) ||
                references[local].Block != home.Id || _accesses.Plan(home.Instructions, local, shape) is not { } planned)
            {
                continue;
            }
            locals.Add(local);
            wholeLoads.Add(load.Offset);
            returns.Add(ret.Offset);
            addresses.UnionWith(planned.Addresses);
            stores.AddRange(planned.Stores);
            loads.AddRange(planned.Loads);
            clears.UnionWith(planned.Clears);
        }
        return locals.Count == 0 ? null : new(locals.ToImmutable(), wholeLoads.ToImmutable(), returns.ToImmutable(), shape,
            addresses.ToImmutable(), stores.ToImmutable(), loads.ToImmutable(), clears.ToImmutable());
    }
}
