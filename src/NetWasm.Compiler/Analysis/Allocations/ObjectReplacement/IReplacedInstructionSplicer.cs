// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReplacedInstructionSplicer
{
    // The body with the instructions at the given indices replaced, numbered from 0, and its branches and exception
    // regions following them. What is kept keeps its call site; what replaces a call is no call of its site.
    CilMethodBody Splice(
        CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<(CilOperation Operation, CilOperand Operand)>> replaced);
}
