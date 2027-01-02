// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IMemberCalleeResolver
{
    // The method that runs when a tree calls the member or creates with it.
    MethodInstanceModel Resolve(MethodInstanceModel member);
}
