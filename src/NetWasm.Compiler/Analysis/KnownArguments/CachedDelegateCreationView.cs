// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateCreationView
{
    // The body to analyze, not to compile: each cached delegate the body reads, or makes and caches when the cache is
    // null, reads as made afresh, so the value after it is the delegate the body makes. The body itself when it has none.
    CilMethodBody AsCreated(CilMethodBody body);
}

// C# caches a lambda that captures nothing, and a method group, in a static field:
// `ldsfld F; dup; brtrue L; pop; <target>; ldftn M; newobj D::.ctor; dup; stsfld F; L:`. The value at L is the field's
// when it is not null, or the new delegate. When every write of F stores a new D over M (ICachedDelegateFieldClassifier),
// both are a D over M, so the load, test and pop become nops and only the new delegate reaches L. The instructions are
// matched past nops, the target is one instruction that pushes one value, and nothing may branch into the window or
// bound a protected region inside it.
internal sealed class CachedDelegateCreationView(
    ICachedDelegateFieldClassifier cachedFields,
    ICalledMethodResolver calledMethods) : ICachedDelegateCreationView
{
    // The window's instructions past nops; the target, fifth, is matched on its own.
    private static readonly CilOperation[] Shape =
    [
        CilOperation.LoadStaticField, CilOperation.Duplicate, CilOperation.BranchIfTrue, CilOperation.Pop,
        CilOperation.Nop, CilOperation.LoadFunction, CilOperation.NewObject, CilOperation.Duplicate,
        CilOperation.StoreStaticField,
    ];

    private readonly ICachedDelegateFieldClassifier _cachedFields = cachedFields ?? throw new ArgumentNullException(nameof(cachedFields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public CilMethodBody AsCreated(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[]? created = null;
        HashSet<int>? entered = null;
        for (var start = 0; start < body.Instructions.Length; start++)
        {
            if (body.Instructions[start].Operation == CilOperation.LoadStaticField &&
                Window(body, start, entered ??= CachedDelegateFieldClassifier.Entered(body)) is { } window)
            {
                created ??= [.. body.Instructions];
                foreach (var position in window[..4])
                {
                    created[position] = body.Instructions[position] with
                    {
                        Operation = CilOperation.Nop,
                        Operand = new CilOperand.None(),
                    };
                }
            }
        }
        return created is null ? body : body with { Instructions = [.. created] };
    }

    // The indices of the window's nine instructions, when the window starts at `start` and its field holds only the
    // delegate it makes.
    private int[]? Window(CilMethodBody body, int start, HashSet<int> entered)
    {
        var window = new int[Shape.Length];
        window[0] = start;
        for (var position = 1; position < Shape.Length; position++)
        {
            window[position] = Next(body, window[position - 1]);
            if (window[position] < 0)
            {
                return null;
            }
        }
        var instructions = body.Instructions;
        var end = window[^1];
        if (!Shape.Select((operation, position) => position == 4
                ? instructions[window[4]].Operation is CilOperation.LoadNull or CilOperation.LoadStaticField or
                    CilOperation.LoadArgument or CilOperation.LoadLocal
                : instructions[window[position]].Operation == operation).All(static matches => matches) ||
            end + 1 >= instructions.Length ||
            instructions[window[2]].Operand is not CilOperand.BranchTarget { Offset: var join } ||
            join != instructions[end + 1].Offset ||
            Enumerable.Range(start + 1, end - start).Any(position => entered.Contains(instructions[position].Offset)))
        {
            return null;
        }
        var field = CilOperands.FieldKey(instructions[start].Operand);
        return field == CilOperands.FieldKey(instructions[end].Operand) &&
            _calledMethods.Resolve(instructions[window[6]]) is { } constructor &&
            _calledMethods.Resolve(instructions[window[5]]) is { } method &&
            _cachedFields.HoldsOnly(field, constructor, method)
                ? window
                : null;
    }

    // The index of the closest instruction after `index` that is no nop, or -1.
    private static int Next(CilMethodBody body, int index)
    {
        do
        {
            index++;
        }
        while (index < body.Instructions.Length && body.Instructions[index].Operation == CilOperation.Nop);
        return index < body.Instructions.Length ? index : -1;
    }
}
