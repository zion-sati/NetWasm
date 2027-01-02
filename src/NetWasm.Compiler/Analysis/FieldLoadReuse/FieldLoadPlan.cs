// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

// The reads and stores of a body that can take part in reuse, by instruction index, and the reads that find the value an
// earlier read or store of their field left.
internal sealed record FieldLoadPlan(
    CilMethodBody Body,
    IReadOnlyDictionary<int, FieldLoadRead> Reads,
    IReadOnlyDictionary<int, FieldLoadKey> Stores,
    IReadOnlySet<int> Reused);
