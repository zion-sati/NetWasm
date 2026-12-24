// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

[Flags]
internal enum RuntimeMemberDescriptorFlags
{
    None = 0,
    Static = 1 << 0,
    Public = 1 << 1,
    InitOnly = 1 << 2,
    Literal = 1 << 3,
    GenericMethod = 1 << 4,
    GenericMethodDefinition = 1 << 5,
    ContainsGenericParameters = 1 << 6,
    ExpressionExecutable = 1 << 7,
}
