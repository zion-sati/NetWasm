// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal interface IMethodArgumentBinder
{
    // The method, of the same declaring type, with these type arguments of its own.
    MethodInstanceModel Bind(MethodInstanceModel method, ImmutableArray<CliTypeIdentity> methodArguments);
}
