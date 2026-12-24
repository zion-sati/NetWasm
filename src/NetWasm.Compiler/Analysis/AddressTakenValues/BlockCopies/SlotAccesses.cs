// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

// How a method's instructions use its locals: where each is stored, how often it is loaded, and which have their address taken.
internal sealed record SlotAccesses(Dictionary<int, List<int>> Stores, Dictionary<int, int> Loads, HashSet<int> Addressed);
