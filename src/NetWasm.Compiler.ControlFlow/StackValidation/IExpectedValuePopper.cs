// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Takes a value that an instruction needs to be of a kind.
internal interface IExpectedValuePopper
{
    void Pop(EvaluationStack stack, CliValueKind expected);
}
