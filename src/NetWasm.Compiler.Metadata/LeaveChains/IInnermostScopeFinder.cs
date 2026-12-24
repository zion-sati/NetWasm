// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IInnermostScopeFinder
{
    // The innermost scope holding each instruction, or -1, in one sweep: scopes open in start order and close at their
    // ends, and the open ones are nested.
    int[] Find(ImmutableArray<CilInstruction> instructions, ExceptionScopes scopes);
}
