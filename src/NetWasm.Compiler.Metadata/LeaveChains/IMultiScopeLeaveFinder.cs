// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IMultiScopeLeaveFinder
{
    // The leaves that exit more than one scope, by the index of the leave.
    IReadOnlyDictionary<int, LeaveExit> Find(ImmutableArray<CilInstruction> instructions, ExceptionScopes scopes, int[] innermost);
}
