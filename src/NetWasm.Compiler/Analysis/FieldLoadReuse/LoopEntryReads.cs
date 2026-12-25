// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

// A body with reads copied ahead of loops, and where in it each loop's own read is, by the index the loop's first
// instruction had.
internal sealed record LoopEntryReads(CilMethodBody Body, IReadOnlyDictionary<int, int> Reads);
