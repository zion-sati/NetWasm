// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The offsets of the body's instructions that its awaits change: the calls taken directly, the virtual calls asked to
// take theirs directly, what configured a task the await takes itself, and the filters and handlers that first drop what
// a throw from a direct call interrupted.
internal sealed record RuntimeAsyncCallOffsets(
    IReadOnlySet<int> Direct,
    IReadOnlySet<int> Virtual,
    IReadOnlySet<int> Dropped,
    IReadOnlySet<int> ClearsDirect);
