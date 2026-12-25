// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncSuspensionDescriber
{
    // Where a call of the method can wait: what its frame holds there, and so which code can go on from it.
    ImmutableArray<SuspensionPoint> Describe(CilMethodBody body, RuntimeAsyncSitePlan plan, RuntimeAsyncFrameSlots frames);
}
