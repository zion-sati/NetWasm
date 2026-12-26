// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface ISupportedReceiverChecker
{
    // A type whose instance methods a member execution runs: a member's owner, or a nullable it can pass.
    bool Check(CliTypeIdentity type);
}
