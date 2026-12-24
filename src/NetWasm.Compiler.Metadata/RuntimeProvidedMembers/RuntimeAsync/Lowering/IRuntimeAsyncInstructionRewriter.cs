// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncInstructionRewriter
{
    // What the lowered body holds in place of an element of the source body at `offset`.
    ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request, CilBodyElement element, int offset);
}
