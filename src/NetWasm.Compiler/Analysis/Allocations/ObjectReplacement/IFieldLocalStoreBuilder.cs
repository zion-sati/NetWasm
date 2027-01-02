// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IFieldLocalStoreBuilder
{
    // The instructions that store the value on the stack as the field's store would.
    ImmutableArray<(CilOperation Operation, CilOperand Operand)> Build(FieldLocal local);
}
