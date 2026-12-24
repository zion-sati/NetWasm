// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncSubscriptionEmitter
{
    // Suspends: the frame's state and contexts, the subscription of a leaf await, and the frame pushed.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, CilBodyLocal frame);
}
