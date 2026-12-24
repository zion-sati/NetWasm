// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncBodyComposer
{
    // The lowered body's elements: what runs before the protected block, the way to a resume point, the source body's
    // rewritten elements and the exits.
    RuntimeAsyncComposedBody Compose(RuntimeAsyncRewriteRequest request);
}
