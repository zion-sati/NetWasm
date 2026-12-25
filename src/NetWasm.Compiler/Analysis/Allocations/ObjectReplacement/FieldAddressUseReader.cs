// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A field's address is also its local's address as long as it is only used for the object it was taken from: to read,
// write or clear the value, or a field of it, or to call one of the value's own methods that does not keep it: from an
// address it keeps, a method can reach the object's next field. The address of a field of the value is followed the same
// way. An access as another type, which reinterprets the field's memory, is refused.
internal sealed class FieldAddressUseReader(
    IStackValueConsumerFinder consumers,
    IAccessedFieldReader fields,
    ICalledMethodResolver calledMethods,
    ICalleeKeptAddressReader keptAddresses,
    ITypeDefinitionResolver typeDefinitions) : IFieldAddressUseReader
{
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeKeptAddressReader _keptAddresses = keptAddresses ?? throw new ArgumentNullException(nameof(keptAddresses));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public int? Read(ObjectReplacementMethod method, int address, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(type);
        var instructions = method.Body.Instructions;
        // Each address of a nested field comes after the one it is taken from, so the walk ends.
        while (_consumers.Find(instructions, method.Entries, address) is { } consumer &&
            CilPrefixes.FirstOf(instructions, consumer) == consumer)
        {
            var taker = instructions[consumer];
            switch (taker.Operation)
            {
                case CilOperation.LoadFieldAddress when Declares(type, taker):
                    address = consumer;
                    type = _fields.Read(taker).Type;
                    break;
                // Taken and dropped.
                case CilOperation.Pop:
                case CilOperation.LoadField or CilOperation.StoreField when Declares(type, taker):
                case CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject
                    when CilOperands.Type(taker.Operand) == type:
                // The call takes the address below its other arguments, as its receiver.
                case CilOperation.Call when _calledMethods.Resolve(taker) is { Definition.IsStatic: false } called &&
                    called.DeclaringType == type && !_keptAddresses.Keeps(called, 0):
                    return consumer;
                default:
                    return null;
            }
        }
        return null;
    }

    // Whether the access is to a field of the type.
    private bool Declares(CliTypeIdentity type, CilInstruction access) =>
        access.Operand is CilOperand.FieldInstance { Value.DeclaringType: var owner }
            ? owner == type
            : type.Shape == CliTypeShape.Named && _typeDefinitions.ResolveTypeIdentity(type).Key == _fields.Read(access).Owner;
}
