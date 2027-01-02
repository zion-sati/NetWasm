// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// A store to an array element, through an address, into an instance field, or into a value local kept in the frame. A static field is left out, since
// its class constructor check can run code between the value and the store.
internal sealed class WholeStoreTypeReader(IInstanceFieldPlaceReader fields, ICilTypeOperandResolver types) : IWholeStoreTypeReader
{
    private readonly IInstanceFieldPlaceReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICilTypeOperandResolver _types = types ?? throw new ArgumentNullException(nameof(types));

    public CliTypeIdentity? Read(StructuredMethod method, CilInstruction store, IReadOnlySet<int> ownedStores, IReadOnlySet<int> unframedLocals)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(ownedStores);
        ArgumentNullException.ThrowIfNull(unframedLocals);
        if (ownedStores.Contains(store.Offset)) return null;
        switch (store.Operation)
        {
            case CilOperation.StoreLocal:
                var local = CilOperandReader.GetIndex(store);
                var type = method.Header.LocalSignatureTypes[local];
                return type.StackKind == CliValueKind.ValueType && !unframedLocals.Contains(local) ? type : null;
            case CilOperation.StoreField:
                return _fields.Read(store)!.Value.Type;
            case CilOperation.StoreArrayElement or CilOperation.StoreObject:
                return _types.Resolve(store, method.Header.MethodInstance);
            default:
                return null;
        }
    }
}
