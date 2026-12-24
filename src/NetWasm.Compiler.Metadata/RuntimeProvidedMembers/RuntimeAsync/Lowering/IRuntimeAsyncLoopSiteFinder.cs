// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncLoopSiteFinder
{
    // The awaits, by offset, that sit in a loop of the source body.
    IReadOnlySet<int> Find(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites);
}
