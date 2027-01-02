// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// An object the body creates has its exact class, as has an argument of a copy that knows it. Any other value has its
// static type, exact where the type has no other class. A copy is the value it copies: a dup, and a local with one
// store, as an inlined callee's parameter is, typed as the callee declares it (IEnumerable<T>) and stored once with
// what the caller passed (its List<T>).
internal sealed class ReferenceTypeFactReader(
    ICreatedTypeReader created,
    ISoleRuntimeTypeClassifier soleTypes) : IReferenceTypeFactReader
{
    private readonly ICreatedTypeReader _created = created ?? throw new ArgumentNullException(nameof(created));
    private readonly ISoleRuntimeTypeClassifier _soleTypes = soleTypes ?? throw new ArgumentNullException(nameof(soleTypes));

    public TypeFact? Read(TypeFactBody body, int consumer) => Read(body, consumer, depth: 0);

    public TypeFact? Read(TypeFactBody body, int consumer, int depth)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The locals whose stores the walk went through, each with what its own type says, innermost last.
        var locals = new List<(int Local, TypeFact? Declared)>();
        var walked = new HashSet<int>();
        TypeFact? fact;
        while (true)
        {
            var instruction = body.Body.Instructions[consumer];
            if (!body.Validated.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
            {
                fact = null;
                break;
            }
            fact = Static(body, instruction.Offset, depth);
            if (body.Origins.Producer(instruction.Offset, stack.Length - 1 - depth) is not { } producer)
            {
                break;
            }
            // A copy's own input is on top of the stack it meets.
            depth = 0;
            var value = body.Body.Instructions[producer];
            if (value.Operation == CilOperation.Duplicate)
            {
                consumer = producer;
                continue;
            }
            if (value is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
                body.SoleStores.TryGetValue(local, out var store))
            {
                if (body.StoredFacts.TryGetValue(local, out var known))
                {
                    fact = known;
                    break;
                }
                // A local stored from itself through others holds null on every path.
                if (!walked.Add(local))
                {
                    break;
                }
                locals.Add((local, fact));
                consumer = store;
                continue;
            }
            if ((value is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }
                    ? body.ArgumentTypes.GetValueOrDefault(argument)
                    : _created.Read(body.Body, value)) is { } exact)
            {
                fact = new(exact, IsExact: true);
            }
            break;
        }
        for (var index = locals.Count - 1; index >= 0; index--)
        {
            fact ??= locals[index].Declared;
            body.StoredFacts[locals[index].Local] = fact;
        }
        return fact;
    }

    private TypeFact? Static(TypeFactBody body, int offset, int depth) =>
        body.StaticTypes.TryGetValue(offset, out var types) && types.ElementAtOrDefault(types.Length - 1 - depth) is
        {
            IsValueType: false,
            StackKind: CliValueKind.ManagedReference,
            Shape: CliTypeShape.Primitive or CliTypeShape.Named or CliTypeShape.GenericInstantiation or
                CliTypeShape.SzArray or CliTypeShape.Array,
        } type
            ? new(type, _soleTypes.IsSole(type))
            : null;
}
