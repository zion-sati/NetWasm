// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// A value-type local a method builds and returns, kept in the caller's return buffer rather than a frame of its own: the
// local, its load before the ret, and the ret.
internal sealed record ReturnBufferLocal(int Local, int Load, int Return);

// A returned local kept in the return shape's lanes (ReturnBufferLocals.FindLanes).
internal sealed record ReturnLanePlan(ImmutableHashSet<int> Locals, ImmutableHashSet<int> WholeLoads,
    ImmutableHashSet<int> Returns, StructResults.StructResultShape Shape,
    ImmutableHashSet<int> Addresses, ImmutableDictionary<int, int> Stores, ImmutableDictionary<int, int> Loads,
    ImmutableHashSet<int> Clears);

// The returned locals kept in the return shape's lanes (FindLanes); the one kept in the caller's buffer is
// ReturnBufferLocalFinder's.
internal static class ReturnBufferLocals
{
    // Where the method returns the value in results, each returned local of that shape lives in the return
    // shape's scratch locals (lanes): its address pushes push nothing, its field stores and loads use the lanes, its
    // initobj clears them, and the ret returns them. Each returning block is taken alone: its local is referenced only
    // there, first cleared (`ldloca V; initobj`), then only through field accesses to the shape's fields, and nothing
    // between its first reference and the ret may collect or take the lanes.
    public static ReturnLanePlan? FindLanes(StructuredMethod method, MethodRootMap roots, StructResults.StructResultShape shape,
        Func<CilInstruction, (int Offset, CliTypeIdentity Type)?> field, Func<int, bool> captured)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(field);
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
            if (home.Exit is not StructuredTerminalExit { Instruction: { Operation: CilOperation.Return } ret }) continue;
            var instructions = home.Instructions;
            if (instructions.IsEmpty || instructions[^1] is not { Operation: CilOperation.LoadLocal } load ||
                !method.InstructionEntryStacks.TryGetValue(ret.Offset, out var stack) || stack is not [CliValueKind.ValueType])
            {
                continue;
            }
            var local = CilOperandReader.GetIndex(load);
            if (method.Header.LocalSignatureTypes[local].StackKind != CliValueKind.ValueType || locals.Contains(local) || captured(local) ||
                method.Blocks.Values.Any(block => block != home && block.Instructions.Any(instruction => Refers(instruction, local))))
            {
                continue;
            }
            var first = instructions.IndexOf(instructions.First(instruction => Refers(instruction, local)));
            if (instructions[first].Operation != CilOperation.LoadLocalAddress || first + 1 >= instructions.Length ||
                instructions[first + 1].Operation != CilOperation.InitializeObject)
            {
                continue;
            }
            var blockAddresses = new List<int>();
            var blockStores = new Dictionary<int, int>();
            var blockLoads = new Dictionary<int, int>();
            var blockClears = new List<int>();
            var valid = true;
            for (var index = first; index < instructions.Length - 1 && valid; index++)
            {
                var instruction = instructions[index];
                // Nothing between may collect or take the lanes: they hold references no root map covers.
                if (!CallResultLanes.KeepsLanes(instruction.Operation))
                {
                    valid = false;
                    break;
                }
                if (!Refers(instruction, local)) continue;
                if (instruction.Operation != CilOperation.LoadLocalAddress || AddressConsumer.Find(instructions, index) is not { } at)
                {
                    valid = false;
                    break;
                }
                blockAddresses.Add(instruction.Offset);
                var taken = instructions[at];
                switch (taken.Operation)
                {
                    case CilOperation.InitializeObject:
                        blockClears.Add(taken.Offset);
                        break;
                    case CilOperation.StoreField or CilOperation.LoadField:
                        var lane = -1;
                        if (field(taken) is { } accessed) lane = shape.LaneOf(accessed.Offset, accessed.Type);
                        if (lane < 0)
                        {
                            valid = false;
                            break;
                        }
                        (taken.Operation == CilOperation.StoreField ? blockStores : blockLoads)[taken.Offset] = lane;
                        break;
                    default:
                        valid = false;
                        break;
                }
            }
            if (!valid) continue;
            locals.Add(local);
            wholeLoads.Add(load.Offset);
            returns.Add(ret.Offset);
            addresses.UnionWith(blockAddresses);
            foreach (var (at, lane) in blockStores) stores[at] = lane;
            foreach (var (at, lane) in blockLoads) loads[at] = lane;
            clears.UnionWith(blockClears);
        }
        return locals.Count == 0 ? null : new(locals.ToImmutable(), wholeLoads.ToImmutable(), returns.ToImmutable(), shape,
            addresses.ToImmutable(), stores.ToImmutable(), loads.ToImmutable(), clears.ToImmutable());
    }

    internal static bool Refers(CilInstruction instruction, int local) =>
        instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress &&
        CilOperandReader.GetIndex(instruction) == local;
}
