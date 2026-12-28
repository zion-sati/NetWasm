// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// Whatever comes from a static field was there. So was what is read out of an object or comes from a call that takes such a
// value, for all the code tells. What the constructor made itself was not.
internal sealed class LiveObjectFinder : ILiveObjectFinder
{
    public ImmutableHashSet<int> Find(InitialValueCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        // A local takes such a value once at most, so there are no more rounds than locals, and mostly one or two.
        var locals = new HashSet<int>();
        while (true)
        {
            var known = locals.Count;
            var (holding, live) = (new HashSet<int>(), ImmutableHashSet.CreateBuilder<int>());
            for (var index = 0; index < code.Instructions.Length; index++)
            {
                var inputs = code.Inputs[index];
                if (Holds(code, index, inputs, locals, holding)) holding.Add(index);
                if (IsLive(code, index, inputs, holding, live)) live.Add(index);
                locals.UnionWith(Given(code, index, inputs, holding));
            }
            if (locals.Count == known) return live.ToImmutable();
        }
    }

    // Whether a value the instruction pushes is such an object or address, or has one in it, as a span or an enumerator does.
    private static bool Holds(InitialValueCode code, int index, ImmutableArray<InitialValueInput> inputs, HashSet<int> locals, HashSet<int> holding) =>
        code.Instructions[index] switch
        {
            {
                Operation: CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.LoadField or CilOperation.LoadObject or
                CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or CilOperation.LoadRectangularArrayElement
            } => true,
            { Operation: CilOperation.LoadLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index local } => locals.Contains(local.Value),
            _ => inputs.Any(input => Holds(input, holding)),
        };

    private static bool Holds(InitialValueInput input, HashSet<int> holding) =>
        input.Kind is not (CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.V128) &&
        (input.Producer is not { } producer || holding.Contains(producer));

    // A new object is none, whatever is in it, and neither is the address of a local. AppFieldEffectFinder answers for the address of a static field.
    private static bool IsLive(InitialValueCode code, int index, ImmutableArray<InitialValueInput> inputs, HashSet<int> holding, ImmutableHashSet<int>.Builder live) =>
        code.Instructions[index].Operation switch
        {
            CilOperation.NewObject or CilOperation.NewArray or CilOperation.NewRectangularArray or CilOperation.NewBoundedRectangularArray or
                CilOperation.Box or CilOperation.LoadLocalAddress or CilOperation.LoadStaticFieldAddress => false,
            CilOperation.Duplicate or CilOperation.CastClass or CilOperation.IsInstance or CilOperation.Unbox or CilOperation.LoadFieldAddress or
                CilOperation.LoadArrayElementAddress or CilOperation.LoadRectangularArrayElementAddress =>
                inputs.IsEmpty || inputs[0].Producer is not { } producer || live.Contains(producer),
            _ => holding.Contains(index),
        };

    // The locals the instruction gives such a value: one it stores into, or whose address it takes beside the value, as the constructor of a span does.
    private static IEnumerable<int> Given(InitialValueCode code, int index, ImmutableArray<InitialValueInput> inputs, HashSet<int> holding)
    {
        if (!inputs.Any(input => Holds(input, holding))) return [];
        return code.Instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored }
            ? [stored.Value]
            : inputs.Select(static input => input.Producer).OfType<int>().Select(producer => code.Instructions[producer])
                .Where(static producer => producer.Operation == CilOperation.LoadLocalAddress).Select(static producer => ((CilOperand.Index)producer.Operand).Value);
    }
}
