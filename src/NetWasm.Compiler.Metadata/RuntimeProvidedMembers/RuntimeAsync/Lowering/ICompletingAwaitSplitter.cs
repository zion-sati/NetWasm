// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface ICompletingAwaitSplitter
{
    // Splits off the awaits that complete at once: a direct await of a method that cannot suspend takes the callee's result
    // as the call returns and saves nothing, so it is no suspension point.
    RuntimeAsyncSiteSplit Split(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites);
}
