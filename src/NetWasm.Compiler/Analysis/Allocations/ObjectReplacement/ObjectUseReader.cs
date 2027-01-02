// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectUseReader(
    IStackValueConsumerFinder consumers,
    IAccessedFieldReader fields,
    IFieldAddressUseReader addresses) : IObjectUseReader
{
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldAddressUseReader _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public ObjectUse? Read(ObjectReplacementMethod method, IReadOnlySet<int> locals, int load)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(locals);
        var instructions = method.Body.Instructions;
        // The consumer comes after the load, so an instruction precedes it.
        if (_consumers.Find(instructions, method.Entries, load) is not { } consumer ||
            instructions[consumer - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned)
        {
            return null;
        }
        return instructions[consumer] switch
        {
            { Operation: CilOperation.LoadField } access => new(load, consumer, ObjectUseKind.Read, _fields.Read(access).Field),
            { Operation: CilOperation.LoadFieldAddress } access when _fields.Read(access) is var field &&
                _addresses.Read(method, consumer, field.Type) is { } end =>
                new(load, consumer, ObjectUseKind.Address, field.Field) { End = end },
            // Not the value stored, which would escape into another object.
            { Operation: CilOperation.StoreField } access when method.EntryStacks.TryGetValue(access.Offset, out var stack) &&
                method.Producers.Find(consumer, stack.Length - 2) == load =>
                new(load, consumer, ObjectUseKind.Write, _fields.Read(access).Field),
            { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var target } }
                when consumer == load + 1 && locals.Contains(target) => new(load, consumer, ObjectUseKind.Copy, null),
            { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse } => new(load, consumer, ObjectUseKind.Test, null),
            { Operation: CilOperation.Pop } => new(load, consumer, ObjectUseKind.Drop, null),
            _ => null,
        };
    }
}
