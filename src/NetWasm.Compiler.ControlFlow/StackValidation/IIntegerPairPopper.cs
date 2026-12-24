// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Takes two integers that combine in arithmetic; the kind they combine to.
internal interface IIntegerPairPopper
{
    CliValueKind Pop(EvaluationStack stack);
}
