// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface ISupportedStructChecker
{
    // A closed struct that is neither nullable nor by-reference-like, held boxed.
    bool Check(CliTypeIdentity type);
}
