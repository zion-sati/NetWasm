// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IStructChangeClassifier
{
    // Whether a member the plan runs may change the struct it runs on.
    bool MayChange(MemberExecutionPlan plan);
}
