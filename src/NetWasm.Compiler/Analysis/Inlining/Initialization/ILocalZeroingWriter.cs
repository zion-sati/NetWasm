// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Initialization;

internal interface ILocalZeroingWriter
{
    // The instructions that zero the given callee locals, numbered from calleeLocalStart in the caller.
    IEnumerable<(CilOperation Operation, CilOperand Operand)> Zero(CilMethodBody body, IEnumerable<int> locals, int calleeLocalStart);
}
