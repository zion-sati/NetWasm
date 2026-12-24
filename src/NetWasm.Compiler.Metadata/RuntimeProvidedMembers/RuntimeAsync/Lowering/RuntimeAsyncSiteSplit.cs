// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The awaits that can suspend, numbered from 1, and by offset those that complete at once.
internal sealed record RuntimeAsyncSiteSplit(
    ImmutableArray<RuntimeAsyncSite> Suspending,
    IReadOnlyDictionary<int, RuntimeAsyncSite> Completing);
