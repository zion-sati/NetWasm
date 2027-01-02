// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface ILocalValueFlow
{
    // The blocks control reaches, each with what the locals hold at its start.
    ImmutableArray<LocalBlock> Find(LocalMethod method);
}
