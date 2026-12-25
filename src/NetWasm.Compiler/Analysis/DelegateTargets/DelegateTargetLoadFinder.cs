// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DelegateTargets;

// A copy of a method for a known delegate calls the delegate's method directly, and once that is inlined each call starts
// with the delegate's target, loaded for the inlined this. The target of a delegate over an instance method of a class is
// never null (its constructor throws) and never changes, so where nothing writes the argument, each load of it finds the same
// object. A local counts when every store to it is such a load of one argument and nothing takes its address.
internal sealed class DelegateTargetLoadFinder(ITypeRepository types, IFieldRepository fields, IBranchTargetFinder branchTargets) : IDelegateTargetLoadFinder
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public ImmutableArray<DelegateTargetLoad> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var delegates = Delegates(body);
        if (delegates.Count == 0) return [];
        var instructions = body.Instructions;
        var sequence = new InstructionSequence(instructions);
        var targets = _branchTargets.Find(instructions);
        var loads = new List<DelegateTargetLoad>();
        var others = new HashSet<int>(body.PinnedLocals);
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not
                { Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } store)
            {
                continue;
            }
            if (store.Operation == CilOperation.StoreLocal && Load(instructions, sequence, index, local) is { } load &&
                delegates.Contains(load.Argument) && !Entered(instructions, targets, load))
            {
                loads.Add(load);
            }
            else
            {
                others.Add(local);
            }
        }
        return
        [
            .. loads.Where(load => !others.Contains(load.Local) &&
                loads.All(other => other.Local != load.Local || other.Argument == load.Argument)),
        ];
    }

    // The arguments that hold a delegate over an instance method of a class, and that nothing writes.
    private static HashSet<int> Delegates(CilMethodBody body)
    {
        var known = body.MethodInstance?.KnownArguments;
        if (known is null) return [];
        var delegates = known.Arguments
            .Where(static argument => argument.Value is KnownDelegateObject { Method: { Definition.IsStatic: false, DeclaringType.IsValueType: false } })
            .Select(static argument => argument.Index)
            .ToHashSet();
        if (delegates.Count > 0)
        {
            delegates.ExceptWith(body.Instructions
                .Where(static instruction => instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress)
                .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
        }
        return delegates;
    }

    private DelegateTargetLoad? Load(ImmutableArray<CilInstruction> instructions, InstructionSequence sequence, int store, int local)
    {
        var read = sequence.Previous(store);
        var start = sequence.Previous(Math.Max(read, 0));
        return start >= 0 && instructions[read] is { Operation: CilOperation.LoadField, Operand: CilOperand.Entity { Key: var field } } &&
            instructions[start] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } && IsTarget(field)
                ? new DelegateTargetLoad(start, store, argument, local)
                : null;
    }

    // Whether a branch lands inside the load, with another object on the stack.
    private static bool Entered(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> targets, DelegateTargetLoad load) =>
        Enumerable.Range(load.Start + 1, load.End - load.Start).Any(index => targets.Contains(instructions[index].Offset));

    private bool IsTarget(EntityKey key) =>
        _fields.GetField(key) is { Name: "_target", DeclaringType: var declaring } &&
        CliTypeIdentity.FromDefinition(_types.GetTypeDefinition(declaring)).CoreLibFullName == "System.Delegate";
}
