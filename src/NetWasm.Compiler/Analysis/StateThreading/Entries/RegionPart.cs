// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Blocks of a protected block that stay together, in order: the one that enters them, and whether they need the handler, as
// some instruction of theirs can throw.
internal sealed record RegionPart(int Entry, ImmutableArray<int> Blocks, bool IsProtected);
