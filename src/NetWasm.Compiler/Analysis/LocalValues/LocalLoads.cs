// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.LocalValues;

// The loads of each local, and how many stores of a local each block has.
internal sealed record LocalLoads(
    IReadOnlyDictionary<int, List<LocalLoad>> Loads, IReadOnlyDictionary<(int Block, int Local), int> Stores);
