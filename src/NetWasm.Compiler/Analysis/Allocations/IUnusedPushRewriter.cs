// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IUnusedPushRewriter
{
    // Removes each push whose value the next instruction pops, in place, keeping the pops of what the push consumed; whether
    // any changed. The entries are the offsets control can reach other than by falling through.
    bool Rewrite(CilInstruction[] instructions, IReadOnlySet<int> entries);
}
