// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A method split by its state: the points control enters it at (its start, then its handlers), and what runs at each point
// a path reaches, in the order the paths reach them.
internal sealed record StatePaths(
    ImmutableArray<StatePoint> Entries, IReadOnlyDictionary<StatePoint, StatePath> Paths, ImmutableArray<StatePoint> Order);
