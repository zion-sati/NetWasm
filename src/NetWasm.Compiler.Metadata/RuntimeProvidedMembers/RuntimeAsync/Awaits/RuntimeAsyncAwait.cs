// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// An await (the AsyncHelpers call at Index) and how the lowering takes it.
internal sealed record RuntimeAsyncAwait(int Index, MethodInstanceModel Helper, CliTypeIdentity Awaited, bool IsAwaiter,
    int? DirectCallOffset, int? VirtualCallOffset, ImmutableArray<int> Dropped, bool ContinuesAnywhere,
    CliTypeIdentity? FusedTask);
