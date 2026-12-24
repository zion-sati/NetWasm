// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// What some operations take from the evaluation stack and leave on it, as ECMA-335 III types them.
internal interface IInstructionStackRule
{
    ImmutableArray<CilOperation> Operations { get; }

    // Runs the stack's instruction, which is one of the operations.
    void Apply(EvaluationStack stack);
}
