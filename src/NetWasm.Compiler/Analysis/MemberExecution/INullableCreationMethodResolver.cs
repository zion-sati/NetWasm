// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface INullableCreationMethodResolver
{
    // The nullable type's static method that makes one from a value.
    MethodInstanceModel Resolve(CliTypeIdentity nullable);
}
