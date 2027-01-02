// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectUseReplacementBuilder(IFieldLocalStoreBuilder stores) : IObjectUseReplacementBuilder
{
    private readonly IFieldLocalStoreBuilder _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public ImmutableArray<(CilOperation Operation, CilOperand Operand)> Build(
        ObjectUse use, CilInstruction consumer, IReadOnlyDictionary<EntityKey, FieldLocal> fieldLocals)
    {
        ArgumentNullException.ThrowIfNull(use);
        ArgumentNullException.ThrowIfNull(consumer);
        ArgumentNullException.ThrowIfNull(fieldLocals);
        return use.Kind switch
        {
            ObjectUseKind.Read => [(CilOperation.LoadLocal, new CilOperand.Index(fieldLocals[use.Field!.Value].Index))],
            ObjectUseKind.Write => _stores.Build(fieldLocals[use.Field!.Value]),
            ObjectUseKind.Address => [(CilOperation.LoadLocalAddress, new CilOperand.Index(fieldLocals[use.Field!.Value].Index))],
            // The object is never null: brtrue always branches, brfalse never.
            ObjectUseKind.Test when consumer.Operation == CilOperation.BranchIfTrue => [(CilOperation.Branch, consumer.Operand)],
            _ => [(CilOperation.Nop, new CilOperand.None())],
        };
    }
}
