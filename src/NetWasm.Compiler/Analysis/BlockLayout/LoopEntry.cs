// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// A loop whose header only leads into a loop inside it: the header, the inner loop's header, and the blocks that branch back
// to the outer one.
internal sealed record LoopEntry(int Header, int Inner, ImmutableArray<int> Latches);
