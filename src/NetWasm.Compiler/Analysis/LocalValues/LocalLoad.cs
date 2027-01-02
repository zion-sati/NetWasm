// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.LocalValues;

// A load of a local at Offset in the block numbered Block, what the local holds there, and how each other local of its class gives
// that; a constant needs none.
internal readonly record struct LocalLoad(int Offset, int Block, HeldValue Held, ImmutableArray<DerivedLoad> Others);
