// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// For each local the body stores to or takes the address of: whether every provider it can hold is plain.
internal interface IProviderLocalFinder
{
    IReadOnlyDictionary<int, bool> Find(HandlerBody body);
}
