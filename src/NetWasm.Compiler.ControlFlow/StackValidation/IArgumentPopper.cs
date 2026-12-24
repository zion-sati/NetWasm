// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Takes a call's arguments, the last first.
internal interface IArgumentPopper
{
    void Pop(EvaluationStack stack, ImmutableArray<CliValueKind> parameterTypes);
}
