// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A natural loop of a method: its header, its blocks, and which of them are in loops inside it.
internal sealed record NaturalLoop(int Header, ImmutableHashSet<int> Blocks, IMembership<int> NestedBlocks);
