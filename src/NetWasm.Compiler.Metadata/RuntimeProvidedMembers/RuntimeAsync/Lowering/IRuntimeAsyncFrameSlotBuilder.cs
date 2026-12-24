// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncFrameSlotBuilder
{
    // The frame of an activation, which every one of its suspensions saves into.
    RuntimeAsyncFrameSlots Build(
        ImmutableArray<RuntimeAsyncSite> sites, ImmutableArray<CliTypeIdentity> parameters, CliTypeIdentity returnType);
}
