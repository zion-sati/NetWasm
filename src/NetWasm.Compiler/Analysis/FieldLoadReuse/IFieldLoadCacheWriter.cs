// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadCacheWriter
{
    // Keeps each reused field's value in a local: every read or store of it writes the local, and each reuse loads it.
    CilMethodBody Write(
        CilMethodBody body,
        IReadOnlyDictionary<int, FieldLoadRead> reads,
        IReadOnlyDictionary<int, FieldLoadKey> stores,
        IReadOnlySet<int> reused);
}
