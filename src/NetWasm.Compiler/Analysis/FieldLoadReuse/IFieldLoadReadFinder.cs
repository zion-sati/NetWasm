// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadReadFinder
{
    // The reads that can take part, by the instruction index of the ldfld or ldsfld.
    Dictionary<int, FieldLoadRead> Find(CilMethodBody body, FieldLoadScan scan);
}
