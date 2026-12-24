// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IDelegateInvokeSupportChecker
{
    // The Invoke of a closed delegate type whose result and parameters a dynamic invoke supports.
    bool Check(MethodInstanceModel method);
}
