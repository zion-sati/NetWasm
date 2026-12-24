// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface ISupportedResultChecker
{
    // A type a member execution returns: one it passes, or a nullable of an integer or float.
    bool Check(CliTypeIdentity type);
}
