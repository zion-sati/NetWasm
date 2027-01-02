// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEvaluatedMethodObstacleFinder
{
    // Why an edited method cannot be compiled alone: the last compile ran its body for a caller; null when it ran none.
    string? Find(EditedMethods analyzed, IReadOnlySet<EntityKey> evaluated);
}
