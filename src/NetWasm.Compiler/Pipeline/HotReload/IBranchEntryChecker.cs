// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IBranchEntryChecker
{
    // Whether a branch of these instructions leads to one of those from the first index to the last.
    bool IsEntered(ImmutableArray<CilInstruction> instructions, int first, int last);
}
