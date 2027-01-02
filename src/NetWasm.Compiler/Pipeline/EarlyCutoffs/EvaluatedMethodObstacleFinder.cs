// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EvaluatedMethodObstacleFinder : IEvaluatedMethodObstacleFinder
{
    public string? Find(EditedMethods analyzed, IReadOnlySet<EntityKey> evaluated)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(evaluated);
        return analyzed.Methods.FirstOrDefault(method => evaluated.Contains(method.Method.Definition.Key)) is { } edited
            ? $"the last compile ran {edited.Method.CanonicalName} for a caller, whose code holds what it returned"
            : null;
    }
}
