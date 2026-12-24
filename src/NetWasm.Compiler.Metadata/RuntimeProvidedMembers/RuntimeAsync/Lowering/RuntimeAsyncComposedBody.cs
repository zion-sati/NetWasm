// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The lowered body's elements, the guard they were composed with and the local their frame is in, where they have one.
internal sealed record RuntimeAsyncComposedBody(
    ImmutableArray<CilBodyElement> Elements,
    RuntimeAsyncGuard Guard,
    CilBodyLocal? Frame);
