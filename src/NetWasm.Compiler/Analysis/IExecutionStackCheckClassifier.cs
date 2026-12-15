// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IExecutionStackCheckClassifier
{
    // Whether the method, with this final body, checks the execution stack (ExecutionStackCheckClassifier).
    bool ChecksExecutionStack(MethodInstanceModel method, CilMethodBody body);
}
