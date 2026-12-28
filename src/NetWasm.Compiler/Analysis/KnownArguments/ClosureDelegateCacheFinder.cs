// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// C# keeps the delegate of a lambda that may be asked for again, as one in the header or the body of a loop, in the closure
// it captures: `c; ldfld <>9__N; dup; brtrue next; pop; c; c; ldftn M; newobj D::.ctor; dup; stloc t; stfld <>9__N; ldloc t;
// next:`. Where every write of the field stores a new D over M and the object it is stored in (ICachedDelegateFieldClassifier),
// the value at `next` is such a delegate, whether it was kept or made. Only a field C# names so counts: such a closure is
// never copied, so what it keeps was made over itself. Nothing may enter part way, or at `next` from elsewhere.
internal sealed class ClosureDelegateCacheFinder(
    IFieldRepository fields,
    ICachedDelegateFieldClassifier cachedFields,
    ICalledMethodResolver calledMethods,
    INonFallthroughEntryFinder entries) : IClosureDelegateCacheFinder
{
    private static readonly CilOperation[] Testing = [CilOperation.LoadField, CilOperation.Duplicate, CilOperation.BranchIfTrue, CilOperation.Pop];

    private static readonly CilOperation[] Making =
    [
        CilOperation.LoadFunction, CilOperation.NewObject, CilOperation.Duplicate, CilOperation.StoreLocal, CilOperation.StoreField,
        CilOperation.LoadLocal,
    ];

    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICachedDelegateFieldClassifier _cachedFields = cachedFields ?? throw new ArgumentNullException(nameof(cachedFields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public ImmutableArray<ClosureDelegateCache> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = ImmutableArray.CreateBuilder<ClosureDelegateCache>();
        IReadOnlySet<int>? entered = null;
        var sequence = new InstructionSequence(body.Instructions);
        for (var read = 0; read < body.Instructions.Length; read++)
        {
            if (body.Instructions[read].Operation == CilOperation.LoadField && Read(sequence, read) is { } cache &&
                !Enumerable.Range(cache.Start + 1, cache.Next - cache.Start - 1)
                    .Any(index => (entered ??= _entries.Find(body)).Contains(body.Instructions[index].Offset)))
            {
                found.Add(cache);
            }
        }
        return found.ToImmutable();
    }

    private ClosureDelegateCache? Read(InstructionSequence sequence, int read)
    {
        var instructions = sequence.Instructions;
        if (Match(sequence, read, Testing) is not [_, _, var test, var pop] || !IsCache(instructions[read]) ||
            ClosureLoad.Before(sequence, read) is not { } closure || Function(sequence, pop) is not { } function ||
            Match(sequence, function, Making) is not [_, var creation, _, var kept, var store, var end] ||
            instructions[kept].Operand != instructions[end].Operand || instructions[store].Operand != instructions[read].Operand ||
            ClosureLoad.Before(sequence, function) is not { } target || !target.IsSameAs(closure) ||
            ClosureLoad.Before(sequence, target.Start) is not { } holder || !holder.IsSameAs(closure) || sequence.Previous(holder.Start) != pop ||
            end + 1 == instructions.Length || !IsTheOnlyWayTo(instructions, test, instructions[end + 1].Offset) ||
            _calledMethods.Resolve(instructions[creation]) is not { } constructor ||
            _calledMethods.Resolve(instructions[function]) is not { } method ||
            !_cachedFields.HoldsOnly(instructions[read].Operand, constructor, method))
        {
            return null;
        }
        return new(closure.Start, read, holder.Start, end + 1);
    }

    private bool IsCache(CilInstruction read) =>
        _fields.GetField(CilOperands.FieldKey(read.Operand)).Name.StartsWith(ClosureLoad.DelegatePrefix, StringComparison.Ordinal);

    // The instructions from the first on, past nops, when they are the operations asked for.
    private static int[]? Match(InstructionSequence sequence, int first, CilOperation[] operations)
    {
        var matched = new int[operations.Length];
        for (var (position, index) = (0, first); position < operations.Length; position++, index = sequence.Next(index))
        {
            if (index >= sequence.Instructions.Length || sequence.Instructions[index].Operation != operations[position]) return null;
            matched[position] = index;
        }
        return matched;
    }

    // The first instruction after the closure's loads.
    private static int? Function(InstructionSequence sequence, int pop)
    {
        var index = sequence.Next(pop);
        while (index < sequence.Instructions.Length &&
            sequence.Instructions[index].Operation is CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadField)
        {
            index = sequence.Next(index);
        }
        return index < sequence.Instructions.Length ? index : null;
    }

    private static bool IsTheOnlyWayTo(ImmutableArray<CilInstruction> instructions, int test, int offset) =>
        instructions.Where(instruction => CilOperands.BranchTargets(instruction.Operand).Contains(offset)).SequenceEqual([instructions[test]]);
}
