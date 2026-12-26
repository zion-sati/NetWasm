// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IAllocationReplacementBuilder
{
    // What an allocation becomes: its arguments, the last on top of the stack, into their locals, the field locals
    // zeroed, then the constructor's stores.
    ImmutableArray<(CilOperation Operation, CilOperand Operand)> Build(
        ReplaceableAllocation allocation,
        ImmutableArray<int> argumentLocals,
        ImmutableArray<(CilOperation Operation, CilOperand Operand)> zeroed,
        IReadOnlyDictionary<EntityKey, FieldLocal> fieldLocals);
}
