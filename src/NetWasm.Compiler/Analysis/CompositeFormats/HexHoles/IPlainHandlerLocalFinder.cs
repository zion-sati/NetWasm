// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// For each local whose address the body takes: whether every handler it holds is built without a custom formatter.
internal interface IPlainHandlerLocalFinder
{
    IReadOnlyDictionary<int, bool> Find(HandlerBody body);
}
