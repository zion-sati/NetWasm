// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IReferenceFreeStructChecker
{
    // Whether no field of the closed struct, or of a struct in it, is a reference or a byref.
    bool Check(CliTypeIdentity type);
}
