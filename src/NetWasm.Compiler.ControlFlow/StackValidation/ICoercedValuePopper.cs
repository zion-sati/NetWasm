// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Takes a value that an argument, a store to a local, argument, field, array element or memory, a box or a return takes:
// one of int32 and native int coerces to the other, and one of float32 and float64 (ECMA-335 III.1.6), which is recorded
// for the rewrite that makes it explicit.
internal interface ICoercedValuePopper
{
    void Pop(EvaluationStack stack, CliValueKind expected);
}
