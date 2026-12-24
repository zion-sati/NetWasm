// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface ISupportedParameterChecker
{
    // A type a member execution passes: a reference, a 32 or 64 bit integer or float, or a struct held boxed.
    bool Check(CliTypeIdentity type);
}
