// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Runs the stack's instruction on it.
internal interface IInstructionStackEffectApplier
{
    void Apply(EvaluationStack stack);
}
