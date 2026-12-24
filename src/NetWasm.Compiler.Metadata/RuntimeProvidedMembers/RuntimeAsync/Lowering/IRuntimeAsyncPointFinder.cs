// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncPointFinder
{
    // The points the resume points are dispatched through.
    ImmutableArray<RuntimeAsyncPoint> Find(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites);
}
