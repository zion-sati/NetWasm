// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

// The caller may pass the address of any storage: another reference it passes, an object's field, an array's element or a
// static can be the same memory, so every store to memory counts. So does the first access to a static of a type with a
// static constructor, which may store anything.
internal sealed class ByRefMemoryChangeDecider(
    IStaticFieldOwnerReader owners,
    ITypeRepository types,
    IMethodRepository methods) : IByRefMemoryChangeDecider
{
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public bool Decide(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation switch
        {
            CilOperation.StoreField or CilOperation.StoreStaticField or CilOperation.StoreObject or CilOperation.CopyObject or
                CilOperation.InitializeObject or CilOperation.CopyBlock or CilOperation.InitializeBlock or
                CilOperation.CompareExchange or CilOperation.StoreArrayElementReference or CilOperation.StoreArrayElement or
                CilOperation.StoreRectangularArrayElement => true,
            CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress =>
                _types.GetTypeDefinition(_owners.Read(instruction).Type).FindStaticConstructor(_methods) is not null,
            _ => false,
        };
    }
}
