// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IConstructibleTypeChecker
{
    // A closed type a constructor may build: a struct held boxed, or a concrete class.
    bool Check(CliTypeIdentity type);
}
