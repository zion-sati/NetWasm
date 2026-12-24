// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncDraftAssembler
{
    // The lowered body's draft: the source body's locals and regions with the lowering's own.
    CilBodyDraft Assemble(
        CilBodyDraft source,
        RuntimeAsyncLocals locals,
        IReadOnlyList<CilBodyLocal> siteLocals,
        RuntimeAsyncComposedBody body,
        IReadOnlyDictionary<int, CilBodyLabel> runStarts);
}
