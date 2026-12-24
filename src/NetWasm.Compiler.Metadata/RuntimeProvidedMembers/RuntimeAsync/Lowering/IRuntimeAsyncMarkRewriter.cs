// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncMarkRewriter
{
    // What the lowered body holds at a mark of the source body, which names the instruction at `offset`.
    ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request, CilBodyElement.Mark mark, int offset);
}
