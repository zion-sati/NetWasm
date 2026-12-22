// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IReturnBufferAddressUseClassifier
{
    // What an instruction does with an address of a returned local's bytes that it takes as the depth-th value it pops
    // (0 the top; a field store's object lies below its value), or null when it may not take it.
    AddressUse? Classify(CilInstruction consumer, int depth, ByteRange range);
}

// A byte range of a returned local.
internal readonly record struct ByteRange(int Offset, int Size);

internal enum AddressUseKind
{
    // The consumer writes the range.
    Write,

    // The consumer reads the range, which must be written already.
    Read,

    // The consumer pushes an address of the range.
    Push,
}

// What a consumer does with an address of a returned local's bytes, and to which of them.
internal readonly record struct AddressUse(AddressUseKind Kind, ByteRange Range);

// The uses of an address of a returned local that keep none of it: initobj writes the bytes it addresses, dup pushes it
// again (each copy is judged where it is consumed), and a field store (as its object), load or address writes, reads
// or addresses that field's bytes within them. A field outside them, the address as the value a ref field stores (an
// alias the rule cannot follow) and every other consumer may not take it.
internal sealed class ReturnBufferAddressUseClassifier(IInstanceFieldPlaceReader fields) : IReturnBufferAddressUseClassifier
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public AddressUse? Classify(CilInstruction consumer, int depth, ByteRange range)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        switch (consumer.Operation)
        {
            case CilOperation.InitializeObject:
                return new(AddressUseKind.Write, range);
            case CilOperation.Duplicate:
                return new(AddressUseKind.Push, range);
            case CilOperation.StoreField when depth != 1:
                return null;
            case CilOperation.StoreField or CilOperation.LoadField or CilOperation.LoadFieldAddress:
                if (_fields.Read(consumer) is not { Offset: var offset, Size: var length } || offset < 0 || length <= 0 ||
                    offset + length > range.Size)
                {
                    return null;
                }
                var field = new ByteRange(range.Offset + offset, length);
                return consumer.Operation switch
                {
                    CilOperation.StoreField => new(AddressUseKind.Write, field),
                    CilOperation.LoadField => new(AddressUseKind.Read, field),
                    _ => new AddressUse(AddressUseKind.Push, field),
                };
            default:
                return null;
        }
    }
}
