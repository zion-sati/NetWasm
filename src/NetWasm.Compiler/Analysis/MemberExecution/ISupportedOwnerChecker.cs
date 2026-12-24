// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface ISupportedOwnerChecker
{
    // A closed type whose members member execution may reach: a reference type, or a struct held boxed.
    bool Check(CliTypeIdentity type);
}
