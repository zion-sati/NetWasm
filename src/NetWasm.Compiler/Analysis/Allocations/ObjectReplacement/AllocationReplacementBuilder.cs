// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class AllocationReplacementBuilder(IFieldLocalStoreBuilder stores) : IAllocationReplacementBuilder
{
    private readonly IFieldLocalStoreBuilder _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public ImmutableArray<(CilOperation Operation, CilOperand Operand)> Build(
        ReplaceableAllocation allocation,
        ImmutableArray<int> argumentLocals,
        ImmutableArray<(CilOperation Operation, CilOperand Operand)> zeroed,
        IReadOnlyDictionary<EntityKey, FieldLocal> fieldLocals)
    {
        ArgumentNullException.ThrowIfNull(allocation);
        ArgumentNullException.ThrowIfNull(fieldLocals);
        var code = ImmutableArray.CreateBuilder<(CilOperation, CilOperand)>();
        for (var argument = argumentLocals.Length - 1; argument >= 0; argument--)
        {
            code.Add((CilOperation.StoreLocal, new CilOperand.Index(argumentLocals[argument])));
        }
        code.AddRange(zeroed);
        foreach (var store in allocation.Stores)
        {
            code.Add(store.Argument is { } argument
                ? (CilOperation.LoadLocal, new CilOperand.Index(argumentLocals[argument]))
                : (store.Constant!.Operation, store.Constant.Operand));
            code.AddRange(_stores.Build(fieldLocals[store.Field]));
        }
        return code.ToImmutable();
    }
}
