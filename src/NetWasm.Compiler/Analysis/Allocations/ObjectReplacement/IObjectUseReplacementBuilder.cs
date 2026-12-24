// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectUseReplacementBuilder
{
    // What the instruction that consumes an object becomes once the object's load is gone.
    ImmutableArray<(CilOperation Operation, CilOperand Operand)> Build(
        ObjectUse use, CilInstruction consumer, IReadOnlyDictionary<EntityKey, FieldLocal> fieldLocals);
}
