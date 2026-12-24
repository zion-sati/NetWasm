// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// The locals the body's first block keeps a `start + index` sum in, and that block, or -1 where there is none.
internal sealed record DerivedSums(int Entry, IReadOnlyDictionary<int, ValueOrigin> Sums);
