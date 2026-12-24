// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;

namespace NetWasm.Compiler.GarbageCollection;

public interface IYoungObjectStoreFinder
{
    // The IL offsets of the method's stores a collector with generations need not be told of: into an object it
    // allocated with no safepoint since, or of null.
    ImmutableHashSet<int> Find(ManagedMethodBody method, IReadOnlyDictionary<int, SafepointRootMap> safepoints);
}

// A collection happens only at a safepoint, so an object the method allocated is young until the next one it
// passes, and a minor collection traces every young object it reaches: a reference stored into the object then
// needs no card. The finder follows each block's evaluation stack and locals from an allocation to the stores that
// take the object as theirs: a field store (stfld) or an element store into the array. A newobj gives a young
// object when its constructor cannot collect, newarr always, and so does this in a constructor whose this is young
// when it starts (CilMethodBody.YoungThisAtEntry), in each block that every path from the start reaches without a
// safepoint, until the block's first. A safepoint ages every object followed; an
// instruction whose stack effect only the method it names decides forgets the stack, though not the locals, as it
// collects nothing; a block starts knowing nothing; a local whose address is taken is never followed. A store of
// null, which ldnull pushed, needs no barrier wherever it stores: it makes no reference to a young object.
public sealed class YoungObjectStoreFinder : IYoungObjectStoreFinder
{
    private readonly IExposedLocalFinder _exposedLocals;
    private readonly IYoungThisBlockFinder _youngThisBlocks;
    private readonly IYoungStoreProver _stores;
    private readonly IYoungInstructionFollower _follower;
    private readonly IYoungStackAger _ager;
    private readonly IYoungStackResetter _resetter;

    internal YoungObjectStoreFinder(
        IExposedLocalFinder exposedLocals,
        IYoungThisBlockFinder youngThisBlocks,
        IYoungStoreProver stores,
        IYoungInstructionFollower follower,
        IYoungStackAger ager,
        IYoungStackResetter resetter)
    {
        _exposedLocals = exposedLocals ?? throw new ArgumentNullException(nameof(exposedLocals));
        _youngThisBlocks = youngThisBlocks ?? throw new ArgumentNullException(nameof(youngThisBlocks));
        _stores = stores ?? throw new ArgumentNullException(nameof(stores));
        _follower = follower ?? throw new ArgumentNullException(nameof(follower));
        _ager = ager ?? throw new ArgumentNullException(nameof(ager));
        _resetter = resetter ?? throw new ArgumentNullException(nameof(resetter));
    }

    public ImmutableHashSet<int> Find(ManagedMethodBody method, IReadOnlyDictionary<int, SafepointRootMap> safepoints)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(safepoints);
        var exposed = _exposedLocals.Find(method.Body);
        var stores = ImmutableHashSet.CreateBuilder<int>();
        var stack = new List<YoungValue>();
        var youngLocals = new HashSet<int>();
        var youngThis = _youngThisBlocks.Find(method, safepoints);
        foreach (var block in method.ControlFlow.Graph.Blocks)
        {
            var instructions = block.Instructions;
            if (instructions.IsDefaultOrEmpty ||
                !method.ControlFlow.InstructionEntryStacks.TryGetValue(instructions[0].Offset, out var entry)) continue;
            _resetter.Reset(stack, entry.Length);
            youngLocals.Clear();
            var thisYoung = youngThis is not null && youngThis[block.Index];
            for (var index = 0; index < instructions.Length; index++)
            {
                var instruction = instructions[index];
                var safepoint = safepoints.TryGetValue(instruction.Offset, out var map);
                if (safepoint)
                {
                    _ager.Age(stack);
                    youngLocals.Clear();
                    thisYoung = false;
                }
                if (_stores.Prove(instruction, stack)) stores.Add(instruction.Offset);
                var next = index + 1 < instructions.Length &&
                    method.ControlFlow.InstructionEntryStacks.TryGetValue(instructions[index + 1].Offset, out var after)
                        ? after
                        : default;
                if (thisYoung && instruction.Operation == CilOperation.LoadArgument &&
                    ((CilOperand.Index)instruction.Operand).Value == 0)
                {
                    stack.Add(YoungValue.Young);
                    if (next.IsDefault) break;
                    if (stack.Count != next.Length) _resetter.Reset(stack, next.Length);
                    continue;
                }
                if (!_follower.Follow(instruction, stack, youngLocals, exposed, map, next)) break;
            }
        }
        return stores.ToImmutable();
    }
}
