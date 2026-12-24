// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IUnreadStoreRewriter
{
    // Turns each store to a local nothing reads into a pop, in place; whether any changed.
    bool Rewrite(CilInstruction[] instructions);
}
