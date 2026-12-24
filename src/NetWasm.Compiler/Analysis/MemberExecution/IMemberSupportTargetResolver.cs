// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IMemberSupportTargetResolver
{
    // The one static method of the member execution support type with the name and parameter count.
    MethodInstanceModel Resolve(string name, int parameterCount);
}
