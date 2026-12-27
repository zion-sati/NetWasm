// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A field's address is also its local's address as long as it is only used for the object it was taken from: to read,
// write or clear the value, or a field of it, or for a call that has it only while it runs. The address of a field of the
// value is followed the same way. An access as another type, which reinterprets the field's memory, is refused.
internal sealed class FieldAddressUseReader(
    IStackValueTakerFinder takers,
    IAccessedFieldReader fields,
    IPartAccessDecider accesses,
    IBorrowingCallClassifier calls) : IFieldAddressUseReader
{
    private readonly IStackValueTakerFinder _takers = takers ?? throw new ArgumentNullException(nameof(takers));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IPartAccessDecider _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IBorrowingCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public int? Read(ObjectReplacementMethod method, int address, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(type);
        var instructions = method.Body.Instructions;
        // Each address of a nested field comes after the one it is taken from, so the walk ends.
        while (_takers.Find(instructions, method.Entries, address) is { Index: var consumer, Beneath: var operand } &&
            CilPrefixes.FirstOf(instructions, consumer) == consumer &&
            _accesses.StaysWithin(instructions[consumer], operand, type))
        {
            var taker = instructions[consumer];
            switch (taker.Operation)
            {
                case CilOperation.Call or CilOperation.CallVirtual:
                    return _calls.Borrows(taker, operand) ? consumer : null;
                // Stored somewhere, as the value over the place it goes to.
                case var _ when operand != 0:
                    return null;
                case CilOperation.LoadFieldAddress:
                    address = consumer;
                    type = _fields.Read(taker).Type;
                    break;
                case CilOperation.Pop or CilOperation.LoadField or CilOperation.StoreField or
                    CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject:
                    return consumer;
                default:
                    return null;
            }
        }
        return null;
    }
}
