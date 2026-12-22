// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadStoreFinder
{
    // The stores whose value a later read can take, by instruction index.
    Dictionary<int, FieldLoadKey> Find(CilMethodBody body, FieldLoadScan scan);
}
