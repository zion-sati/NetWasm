// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.HotReload;

// What a body's calls are rewritten with: the slotted functions, each with its type's index, and the table that holds
// them.
internal sealed record SlottedCalls(IReadOnlyDictionary<uint, uint> Types, uint Table);
